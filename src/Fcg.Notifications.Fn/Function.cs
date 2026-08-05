using System.Text.Json;
using Amazon.Lambda.Core;
using Amazon.Lambda.Serialization.SystemTextJson;
using Fcg.Notifications.Fn.Abstractions;
using MassTransit.Serialization;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

// Declara o serializador usado pelo runtime na entrada e na saída. É o que faz o
// parâmetro do método de entrada chegar como elemento JSON bruto.
[assembly: LambdaSerializer(typeof(DefaultLambdaJsonSerializer))]

namespace Fcg.Notifications.Fn;

// Orquestra o lote de mensagens recebido. Para cada mensagem: decodifica, abre o escopo
// de log, verifica se já foi processada, despacha e aplica a política de erro. Não
// conhece o mapeamento de negócio.
public sealed class Function(
    IIdempotencyStore idempotency,
    MessageDispatcher dispatcher,
    ILogger<Function> logger
)
{
    // Preguiçoso e estático: a composição custa a construção do cliente do banco e é
    // reaproveitada por todas as invocações que caírem na mesma instância de execução.
    private static readonly Lazy<IServiceProvider> s_provedor = new(Startup.Construir);

    private static T Dep<T>()
        where T : notnull => s_provedor.Value.GetRequiredService<T>();

    // O runtime ativa o tipo sem argumentos, então esta sobrecarga existe para satisfazê-lo.
    // O construtor primário permanece, e é por ele que os testes injetam dublês.
    public Function()
        : this(Dep<IIdempotencyStore>(), Dep<MessageDispatcher>(), Dep<ILogger<Function>>()) { }

    // Entrada invocada pelo runtime. O token deriva do tempo restante da execução, para
    // que um estouro de tempo cancele o processamento de forma cooperativa em vez de ser
    // interrompido no meio de uma mensagem.
    public async Task HandleAsync(JsonElement evento, ILambdaContext context)
    {
        using CancellationTokenSource cts = new(context.RemainingTime);

        await ProcessarLoteAsync(evento, cts.Token);
    }

    // O gatilho entrega o payload como elemento JSON bruto. A raiz agrupa as mensagens
    // por fila, em listas.
    internal async Task ProcessarLoteAsync(JsonElement evento, CancellationToken ct)
    {
        foreach (string base64Body in ExtrairMensagens(evento))
        {
            MessageEnvelope envelope;

            // A decodificação é protegida à parte: envelope malformado é falha de uma
            // mensagem só e não pode derrubar o lote inteiro. Fica fora do escopo de log
            // porque, sem envelope decodificado, ainda não há identificador para nomeá-lo.
            try
            {
                envelope = EnvelopeParser.Parse(base64Body);
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Envelope malformado. Descartando após registro.");
                continue;
            }

            // O escopo abre antes da região protegida, e não dentro dela, para que os
            // registros dos blocos de captura também o carreguem: o registro de descarte é
            // justamente o que se procura quando uma mensagem desaparece.
            using IDisposable? escopo = logger.BeginScope(
                new Dictionary<string, object>
                {
                    ["messageId"] = envelope.MessageId ?? "desconhecido",
                    ["correlationId"] = envelope.CorrelationId ?? "desconhecido",
                }
            );

            try
            {
                if (envelope.MessageId is null)
                {
                    throw new InvalidOperationException(
                        "Mensagem sem identificador, não é possível deduplicar."
                    );
                }

                if (!await idempotency.TryMarkAsync(envelope.MessageId, ct))
                {
                    logger.LogInformation("Mensagem já processada anteriormente. Ignorando.");
                    continue;
                }

                await dispatcher.DispatchAsync(envelope, ct);

                try
                {
                    await idempotency.MarcarConclusaoAsync(envelope.MessageId, ct);
                }
                catch (Exception ex)
                {
                    // O efeito de negócio já aconteceu, então esta falha não pode ser
                    // tratada como falha do despacho: relançar pediria reentrega de uma
                    // mensagem já processada e duplicaria o efeito. A reserva vence sozinha
                    // e uma eventual reentrega reprocessa, o que é preferível a duplicar.
                    logger.LogError(ex, "Falha ao concluir a marcação de mensagem processada.");
                }
            }
            catch (Exception ex) when (ClassificadorErro.EhTransiente(ex))
            {
                // Falha temporária: relança para que a mensagem seja reentregue.
                logger.LogWarning(ex, "Falha temporária. Relançando para nova entrega.");
                throw;
            }
            catch (Exception ex)
            {
                // Falha definitiva: registra e absorve, para que uma única mensagem
                // problemática não impeça o processamento das demais do lote.
                logger.LogError(ex, "Mensagem inválida. Descartando após registro.");
            }
        }
    }

    // A raiz do gatilho agrupa as mensagens por fila. Cada mensagem carrega o corpo
    // codificado em base64 no campo de dado. Percorre todas as filas e todas as
    // mensagens, sem assumir mensagem única, porque o contrato é de lista.
    private static IEnumerable<string> ExtrairMensagens(JsonElement evento)
    {
        if (!evento.TryGetProperty("rmqMessagesByQueue", out JsonElement porFila))
        {
            yield break;
        }

        foreach (JsonProperty fila in porFila.EnumerateObject())
        {
            foreach (JsonElement mensagem in fila.Value.EnumerateArray())
            {
                // Mensagem sem corpo utilizável é descartada aqui em vez de lançar. Como
                // este método é um iterador preguiçoso, uma exceção daqui nasceria no
                // cabeçalho do laço que o consome, fora da região protegida, e derrubaria o
                // lote inteiro em vez de descartar uma mensagem só.
                if (
                    mensagem.TryGetProperty("data", out JsonElement dado)
                    && dado.GetString() is { Length: > 0 } corpo
                )
                {
                    yield return corpo;
                }
            }
        }
    }
}

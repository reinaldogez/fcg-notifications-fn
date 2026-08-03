using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Fcg.Contracts.Enums;
using MassTransit.Serialization;

namespace Fcg.Notifications.Fn.Tests;

// Lê a amostra do gatilho copiada para o diretório de saída, para que a decodificação
// seja exercitada contra o payload de fio e não contra um documento escrito à mão.
internal static class PayloadFixture
{
    private const string UrnUsuario = "urn:message:Fcg.Contracts.Events:UserCreatedEvent";
    private const string UrnPagamento = "urn:message:Fcg.Contracts.Events:PaymentProcessedEvent";
    private const string FilaSintetica = "sintetica.fcg-notifications-fn::/";

    public static string PrimeiraMensagemBase64()
    {
        using var documento = JsonDocument.Parse(File.ReadAllText(Caminho()));

        JsonElement porFila = documento.RootElement.GetProperty("rmqMessagesByQueue");
        JsonElement primeiraFila = porFila.EnumerateObject().First().Value;
        JsonElement primeiraMensagem = primeiraFila.EnumerateArray().First();

        return primeiraMensagem.GetProperty("data").GetString()
            ?? throw new InvalidOperationException("Campo de dado vazio na amostra.");
    }

    // A raiz da amostra capturada, na forma exata em que o gatilho a entrega.
    public static JsonElement LoteReal()
    {
        using var documento = JsonDocument.Parse(File.ReadAllText(Caminho()));

        return documento.RootElement.Clone();
    }

    // Monta uma raiz de gatilho com os corpos informados, na mesma forma da amostra: um
    // agrupamento por fila apontando para a lista de mensagens. É o que permite exercitar
    // lote de mais de uma mensagem, que a amostra não tem.
    public static JsonElement Lote(params string[] mensagensBase64)
    {
        JsonArray mensagens = [];

        foreach (string dado in mensagensBase64)
        {
            mensagens.Add(new JsonObject { ["data"] = dado });
        }

        JsonObject raiz = new()
        {
            ["rmqMessagesByQueue"] = new JsonObject { [FilaSintetica] = mensagens },
        };

        using var documento = JsonDocument.Parse(raiz.ToJsonString());

        return documento.RootElement.Clone();
    }

    // O caso de criação de usuário sai da amostra capturada. Os dois casos de pagamento
    // são montados aqui porque a amostra não contém nenhum evento de pagamento; eles
    // provam roteamento, não fidelidade de fio.
    public static MessageEnvelope Envelope(string caso) =>
        caso switch
        {
            "user-created" => EnvelopeParser.Parse(PrimeiraMensagemBase64()),
            "payment-approved" => Sintetizar(
                UrnPagamento,
                CorpoDePagamento(PaymentStatus.Approved, null)
            ),
            "payment-rejected" => Sintetizar(
                UrnPagamento,
                CorpoDePagamento(PaymentStatus.Rejected, "Cartão recusado")
            ),
            // A amostra ainda não traz envelope de pagamento vindo do fio. Sintetizar aqui
            // seria ler o documento com as mesmas opções usadas para escrevê-lo, o que não
            // exercita a convenção do produtor — que é o único motivo de este caso existir
            // separado dos dois acima. Quando a amostra ganhar o envelope capturado, este
            // ramo passa a lê-lo em vez de lançar.
            "payment-capturado" => throw new InvalidOperationException(
                "A amostra ainda não contém envelope de pagamento capturado do ambiente real."
            ),
            _ => throw new ArgumentOutOfRangeException(
                nameof(caso),
                caso,
                "Caso de envelope não previsto."
            ),
        };

    public static MessageEnvelope EnvelopeComTipo(string urn) => Sintetizar(urn, new JsonObject());

    // Desserializa o corpo pelas mesmas opções da produção, para que o teste de contrato
    // exercite a convenção de serialização do produtor e não uma leitura própria.
    public static T LerEvento<T>(string caso)
    {
        MessageEnvelope envelope = Envelope(caso);

        if (envelope.Message is not JsonElement corpo)
        {
            throw new InvalidOperationException(
                $"Corpo do envelope em formato inesperado para {typeof(T).Name}."
            );
        }

        return corpo.Deserialize<T>(SystemTextJsonMessageSerializer.Options)
            ?? throw new InvalidOperationException($"Corpo nulo para {typeof(T).Name}.");
    }

    public static string Base64DeUsuario(string messageId, string correlationId) =>
        Codificar(MontarEnvelope(UrnUsuario, CorpoDeUsuario(), messageId, correlationId));

    public static string Base64ComTipo(string urn) =>
        Codificar(MontarEnvelope(urn, new JsonObject(), Guid.NewGuid().ToString(), null));

    public static string Base64SemIdentificador() =>
        Codificar(MontarEnvelope(UrnUsuario, CorpoDeUsuario(), null, null));

    private static JsonObject CorpoDeUsuario() =>
        new()
        {
            ["eventVersion"] = 1,
            ["occurredAt"] = DateTimeOffset.UtcNow.ToString("O"),
            ["userId"] = Guid.NewGuid().ToString(),
            ["name"] = "Ana",
            ["email"] = "ana@fcg.com",
        };

    private static JsonObject CorpoDePagamento(PaymentStatus status, string? motivo) =>
        new()
        {
            ["eventVersion"] = 1,
            ["occurredAt"] = DateTimeOffset.UtcNow.ToString("O"),
            ["paymentId"] = Guid.NewGuid().ToString(),
            ["orderId"] = Guid.NewGuid().ToString(),
            ["userEmail"] = "ana@fcg.com",
            ["userName"] = "Ana",
            ["gameId"] = Guid.NewGuid().ToString(),
            ["gameName"] = "Hades",
            // o produtor transporta valor monetário como texto, e é assim que a leitura
            // precisa aceitá-lo
            ["price"] = "199.90",
            ["status"] = (int)status,
            ["rejectionReason"] = motivo,
        };

    // Passa pelo mesmo decodificador da produção, para que o envelope montado chegue ao
    // roteador pelo caminho que uma mensagem real percorreria.
    private static MessageEnvelope Sintetizar(string urnTipo, JsonObject corpo) =>
        EnvelopeParser.Parse(
            Codificar(MontarEnvelope(urnTipo, corpo, Guid.NewGuid().ToString(), null))
        );

    private static JsonObject MontarEnvelope(
        string urnTipo,
        JsonObject corpo,
        string? messageId,
        string? correlationId
    ) =>
        new()
        {
            ["messageId"] = messageId,
            ["correlationId"] = correlationId,
            ["conversationId"] = Guid.NewGuid().ToString(),
            ["sourceAddress"] = "rabbitmqs://broker/fcg-payments",
            ["destinationAddress"] = "rabbitmqs://broker/payment-processed",
            ["messageType"] = new JsonArray(urnTipo),
            ["message"] = corpo,
            ["sentTime"] = DateTimeOffset.UtcNow.ToString("O"),
        };

    private static string Codificar(JsonObject envelope) =>
        Convert.ToBase64String(Encoding.UTF8.GetBytes(envelope.ToJsonString()));

    private static string Caminho() => Path.Combine("Fixtures", "payload-esm-real.json");
}

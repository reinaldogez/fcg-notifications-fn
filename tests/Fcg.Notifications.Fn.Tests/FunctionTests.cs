using System.Text.Json;
using Fcg.Notifications.Fn.Abstractions;
using Fcg.Notifications.Fn.Handlers;
using Fcg.Notifications.Fn.Tests.Idempotencia;
using FluentAssertions;
using MassTransit.Serialization;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Testing;

namespace Fcg.Notifications.Fn.Tests;

// Orquestração do lote: percurso, deduplicação, escopo de log e política de erro. O
// roteador é o real; a fronteira de deduplicação é substituída por dublê.
public class FunctionTests
{
    private static readonly TimeSpan s_prazoEmAndamento = TimeSpan.FromSeconds(60);

    [Fact]
    public async Task DeveProcessarLoteRealProduzindoBoasVindasUmaVez()
    {
        var contexto = new ContextoDeFuncao();

        await contexto.Funcao.ProcessarLoteAsync(PayloadFixture.LoteReal(), CancellationToken.None);

        contexto.BoasVindas.Collector.GetSnapshot().Should().ContainSingle();
        contexto.Confirmacao.Collector.GetSnapshot().Should().BeEmpty();
        contexto.Recusa.Collector.GetSnapshot().Should().BeEmpty();
    }

    [Fact]
    public async Task DeveIgnorarMensagemJaMarcadaESeguirOLaco()
    {
        MessageEnvelope envelope = PayloadFixture.Envelope("user-created");
        var contexto = new ContextoDeFuncao(new IdempotencyStoreEmMemoria(envelope.MessageId!));

        await contexto.Funcao.ProcessarLoteAsync(PayloadFixture.LoteReal(), CancellationToken.None);

        contexto.BoasVindas.Collector.GetSnapshot().Should().BeEmpty();
        contexto
            .Orquestrador.Collector.GetSnapshot()
            .Should()
            .ContainSingle()
            .Which.Level.Should()
            .Be(LogLevel.Information);
    }

    [Fact]
    public async Task DeveAbsorverEnvelopeSemIdentificadorComoFalhaDefinitiva()
    {
        var contexto = new ContextoDeFuncao();
        JsonElement lote = PayloadFixture.Lote(PayloadFixture.Base64SemIdentificador());

        await contexto.Funcao.ProcessarLoteAsync(lote, CancellationToken.None);

        contexto.BoasVindas.Collector.GetSnapshot().Should().BeEmpty();
        contexto
            .Orquestrador.Collector.GetSnapshot()
            .Should()
            .ContainSingle()
            .Which.Level.Should()
            .Be(LogLevel.Error);
    }

    // A decodificação do envelope acontece por mensagem e precisa estar protegida: um
    // corpo malformado é falha de uma mensagem só, e escapar daqui derrubaria o lote
    // inteiro em vez de descartar a mensagem problemática.
    [Fact]
    public async Task DeveAbsorverEnvelopeMalformadoComoFalhaDefinitiva()
    {
        var contexto = new ContextoDeFuncao();
        string corpoInvalido = Convert.ToBase64String(
            System.Text.Encoding.UTF8.GetBytes("{isto nao e json valido")
        );
        JsonElement lote = PayloadFixture.Lote(corpoInvalido);

        await contexto.Funcao.ProcessarLoteAsync(lote, CancellationToken.None);

        contexto.BoasVindas.Collector.GetSnapshot().Should().BeEmpty();
        contexto
            .Orquestrador.Collector.GetSnapshot()
            .Should()
            .ContainSingle()
            .Which.Level.Should()
            .Be(LogLevel.Error);
    }

    [Fact]
    public async Task DeveRelancarFalhaTemporariaVindaDoRoteamento()
    {
        var contexto = new ContextoDeFuncao(
            falhaNoRoteamento: new TimeoutException("Destino indisponível.")
        );

        Func<Task> acao = () =>
            contexto.Funcao.ProcessarLoteAsync(PayloadFixture.LoteReal(), CancellationToken.None);

        await acao.Should().ThrowAsync<TimeoutException>();
    }

    [Fact]
    public async Task DeveAbsorverFalhaDefinitivaESeguirComAsMensagensSeguintes()
    {
        var contexto = new ContextoDeFuncao();
        JsonElement lote = PayloadFixture.Lote(
            PayloadFixture.Base64ComTipo("urn:message:Outro:Evento"),
            PayloadFixture.PrimeiraMensagemBase64()
        );

        await contexto.Funcao.ProcessarLoteAsync(lote, CancellationToken.None);

        contexto
            .Orquestrador.Collector.GetSnapshot()
            .Should()
            .ContainSingle()
            .Which.Level.Should()
            .Be(LogLevel.Error);
        contexto.BoasVindas.Collector.GetSnapshot().Should().ContainSingle();
    }

    // A prova de que a marcação da primeira tentativa não suprime o efeito na reentrega: a
    // reserva da tentativa que falhou vence sem ser promovida, então a segunda entrega
    // volta a obtê-la e despacha. O efeito acontece uma vez, não zero nem duas.
    [Fact]
    public async Task DeveProduzirEfeitoUmaVezQuandoPrimeiraEntregaFalhaTemporariamente()
    {
        var relogio = new RelogioDeTeste();
        var idempotencia = new IdempotencyStoreEmMemoria(relogio.Agora, s_prazoEmAndamento);
        var contexto = new ContextoDeFuncao(
            idempotencia,
            falhaNoRoteamento: new TimeoutException("Destino indisponível."),
            falharApenasNaPrimeiraChamada: true
        );

        Func<Task> primeiraEntrega = () =>
            contexto.Funcao.ProcessarLoteAsync(PayloadFixture.LoteReal(), CancellationToken.None);

        await primeiraEntrega.Should().ThrowAsync<TimeoutException>();
        contexto.BoasVindas.Collector.GetSnapshot().Should().BeEmpty();

        // A reentrega do broker só chega depois de a reserva da tentativa anterior vencer.
        relogio.Avancar(s_prazoEmAndamento.Add(TimeSpan.FromSeconds(1)));

        await contexto.Funcao.ProcessarLoteAsync(PayloadFixture.LoteReal(), CancellationToken.None);

        contexto.BoasVindas.Collector.GetSnapshot().Should().ContainSingle();
    }

    [Fact]
    public async Task DeveCarregarIdentificacaoECorrelacaoNoEscopoDoRegistro()
    {
        string identificador = Guid.NewGuid().ToString();
        string correlacao = Guid.NewGuid().ToString();
        var contexto = new ContextoDeFuncao(new IdempotencyStoreEmMemoria(identificador));
        JsonElement lote = PayloadFixture.Lote(
            PayloadFixture.Base64DeUsuario(identificador, correlacao)
        );

        await contexto.Funcao.ProcessarLoteAsync(lote, CancellationToken.None);

        FakeLogRecord registro = contexto
            .Orquestrador.Collector.GetSnapshot()
            .Should()
            .ContainSingle()
            .Subject;
        var escopo =
            (IReadOnlyDictionary<string, object>)registro.Scopes.Should().ContainSingle().Subject!;

        escopo["messageId"].Should().Be(identificador);
        escopo["correlationId"].Should().Be(correlacao);
    }

    // O registro de descarte é o que se procura quando uma mensagem desaparece, então é
    // onde a identificação mais importa. O caminho de sucesso registra dentro da região
    // protegida e não prova nada sobre os blocos de captura: só um descarte prova que o
    // escopo continua vivo quando o tratamento de erro registra.
    [Fact]
    public async Task DeveCarregarIdentificacaoNoEscopoDoRegistroDeDescarte()
    {
        var contexto = new ContextoDeFuncao();
        string base64 = PayloadFixture.Base64ComTipo("urn:message:Outro:Evento");
        string identificador = EnvelopeParser.Parse(base64).MessageId!;

        await contexto.Funcao.ProcessarLoteAsync(
            PayloadFixture.Lote(base64),
            CancellationToken.None
        );

        FakeLogRecord registro = contexto
            .Orquestrador.Collector.GetSnapshot()
            .Should()
            .ContainSingle()
            .Subject;
        registro.Level.Should().Be(LogLevel.Error);

        var escopo =
            (IReadOnlyDictionary<string, object>)registro.Scopes.Should().ContainSingle().Subject!;

        escopo["messageId"].Should().Be(identificador);
    }
}

// Os handlers herdados apenas registram, então o registrador falso de cada um é o ponto de
// observação do efeito. O registrador do orquestrador é onde o escopo por mensagem aparece.
internal sealed class ContextoDeFuncao
{
    public ContextoDeFuncao(
        IIdempotencyStore? idempotencia = null,
        Exception? falhaNoRoteamento = null,
        bool falharApenasNaPrimeiraChamada = false
    )
    {
        Idempotencia = idempotencia ?? new IdempotencyStoreEmMemoria();

        ILogger<EnviarBoasVindasHandler> logBoasVindas = falhaNoRoteamento is null
            ? BoasVindas
            : new LoggerQueFalha<EnviarBoasVindasHandler>(
                falhaNoRoteamento,
                falharApenasNaPrimeiraChamada ? BoasVindas : null
            );

        Funcao = new Function(
            Idempotencia,
            new MessageDispatcher(
                new EnviarBoasVindasHandler(logBoasVindas),
                new EnviarConfirmacaoHandler(Confirmacao),
                new EnviarRecusaHandler(Recusa)
            ),
            Orquestrador
        );
    }

    public IIdempotencyStore Idempotencia { get; }

    public FakeLogger<EnviarBoasVindasHandler> BoasVindas { get; } = new();

    public FakeLogger<EnviarConfirmacaoHandler> Confirmacao { get; } = new();

    public FakeLogger<EnviarRecusaHandler> Recusa { get; } = new();

    public FakeLogger<Function> Orquestrador { get; } = new();

    public Function Funcao { get; }
}

// Registrador que falha ao registrar. Como o efeito dos handlers herdados é registrar em
// log, é por aqui que uma falha nasce dentro do roteamento sem tocar em código herdado nem
// exigir interface criada só para teste. Quando recebe um sucessor, falha apenas na
// primeira chamada e delega as seguintes — é o que permite exercitar a entrega que falha e
// a reentrega que conclui com o mesmo roteador.
internal sealed class LoggerQueFalha<T>(Exception falha, ILogger<T>? sucessor = null) : ILogger<T>
{
    private int _chamadas;

    public IDisposable? BeginScope<TState>(TState state)
        where TState : notnull => null;

    public bool IsEnabled(LogLevel logLevel) => true;

    public void Log<TState>(
        LogLevel logLevel,
        EventId eventId,
        TState state,
        Exception? exception,
        Func<TState, Exception?, string> formatter
    )
    {
        if (sucessor is null || Interlocked.Increment(ref _chamadas) == 1)
        {
            throw falha;
        }

        sucessor.Log(logLevel, eventId, state, exception, formatter);
    }
}

// Relógio controlado pelo teste, para que o vencimento da reserva seja exercitado sem
// esperar tempo real.
internal sealed class RelogioDeTeste
{
    private DateTimeOffset _agora = DateTimeOffset.UtcNow;

    public Func<DateTimeOffset> Agora => () => _agora;

    public void Avancar(TimeSpan intervalo) => _agora = _agora.Add(intervalo);
}

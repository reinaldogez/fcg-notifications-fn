using Fcg.Notifications.Fn.Handlers;
using FluentAssertions;
using MassTransit.Serialization;
using Microsoft.Extensions.Logging.Testing;

namespace Fcg.Notifications.Fn.Tests;

public class MessageDispatcherTests
{
    [Fact]
    public async Task DeveRotearCriacaoDeUsuarioParaBoasVindas()
    {
        var contexto = new ContextoDeDispatch();
        MessageEnvelope envelope = PayloadFixture.Envelope("user-created");

        await contexto.Dispatcher.DispatchAsync(envelope, CancellationToken.None);

        contexto.BoasVindas.Collector.GetSnapshot().Should().ContainSingle();
        contexto.Confirmacao.Collector.GetSnapshot().Should().BeEmpty();
        contexto.Recusa.Collector.GetSnapshot().Should().BeEmpty();
    }

    [Fact]
    public async Task DeveRotearPagamentoAprovadoParaConfirmacao()
    {
        var contexto = new ContextoDeDispatch();
        MessageEnvelope envelope = PayloadFixture.Envelope("payment-approved");

        await contexto.Dispatcher.DispatchAsync(envelope, CancellationToken.None);

        contexto.Confirmacao.Collector.GetSnapshot().Should().ContainSingle();
        contexto.Recusa.Collector.GetSnapshot().Should().BeEmpty();
    }

    [Fact]
    public async Task DeveRotearPagamentoRecusadoParaRecusa()
    {
        var contexto = new ContextoDeDispatch();
        MessageEnvelope envelope = PayloadFixture.Envelope("payment-rejected");

        await contexto.Dispatcher.DispatchAsync(envelope, CancellationToken.None);

        contexto.Recusa.Collector.GetSnapshot().Should().ContainSingle();
        contexto.Confirmacao.Collector.GetSnapshot().Should().BeEmpty();
    }

    [Fact]
    public async Task DeveRejeitarTipoDeMensagemDesconhecido()
    {
        var contexto = new ContextoDeDispatch();
        MessageEnvelope envelope = PayloadFixture.EnvelopeComTipo("urn:message:Outro:Evento");

        Func<Task> acao = () => contexto.Dispatcher.DispatchAsync(envelope, CancellationToken.None);

        await acao.Should().ThrowAsync<NotSupportedException>();
    }
}

// Os handlers herdados apenas registram em log, então o registrador falso de cada um é o
// ponto de observação do roteamento; nenhum deles precisa de interface criada para teste.
internal sealed class ContextoDeDispatch
{
    public ContextoDeDispatch() =>
        Dispatcher = new MessageDispatcher(
            new EnviarBoasVindasHandler(BoasVindas),
            new EnviarConfirmacaoHandler(Confirmacao),
            new EnviarRecusaHandler(Recusa)
        );

    public FakeLogger<EnviarBoasVindasHandler> BoasVindas { get; } = new();

    public FakeLogger<EnviarConfirmacaoHandler> Confirmacao { get; } = new();

    public FakeLogger<EnviarRecusaHandler> Recusa { get; } = new();

    public MessageDispatcher Dispatcher { get; }
}

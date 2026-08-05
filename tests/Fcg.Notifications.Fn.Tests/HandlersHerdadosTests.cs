using Fcg.Notifications.Fn.Commands;
using Fcg.Notifications.Fn.Handlers;
using FluentAssertions;
using Microsoft.Extensions.Logging.Testing;

namespace Fcg.Notifications.Fn.Tests;

public class HandlersHerdadosTests
{
    [Fact]
    public async Task DeveRegistrarBoasVindasComNomeEEmail()
    {
        FakeLogger<EnviarBoasVindasHandler> logger = new();
        EnviarBoasVindasHandler handler = new(logger);

        await handler.HandleAsync(
            new BoasVindasCommand("ana@fcg.com", "Ana"),
            CancellationToken.None
        );

        FakeLogRecord registro = logger.Collector.GetSnapshot().Single();
        registro.Message.Should().Contain("Ana").And.Contain("ana@fcg.com");
    }

    [Fact]
    public async Task DeveRegistrarConfirmacaoComJogoEPedido()
    {
        FakeLogger<EnviarConfirmacaoHandler> logger = new();
        EnviarConfirmacaoHandler handler = new(logger);
        var pedidoId = Guid.NewGuid();

        await handler.HandleAsync(
            new ConfirmacaoCompraCommand("ana@fcg.com", "Ana", "Hades", pedidoId),
            CancellationToken.None
        );

        FakeLogRecord registro = logger.Collector.GetSnapshot().Single();
        registro.Message.Should().Contain("Hades").And.Contain(pedidoId.ToString());
    }

    [Fact]
    public async Task DeveRegistrarRecusaComMotivo()
    {
        FakeLogger<EnviarRecusaHandler> logger = new();
        EnviarRecusaHandler handler = new(logger);

        await handler.HandleAsync(
            new RecusaCompraCommand(
                "ana@fcg.com",
                "Ana",
                "Hades",
                Guid.NewGuid(),
                "Cartão recusado"
            ),
            CancellationToken.None
        );

        FakeLogRecord registro = logger.Collector.GetSnapshot().Single();
        registro.Message.Should().Contain("Cartão recusado");
    }

    [Fact]
    public async Task DeveIncluirPrefixoEmTodasAsMensagens()
    {
        FakeLogger<EnviarBoasVindasHandler> boasVindas = new();
        FakeLogger<EnviarConfirmacaoHandler> confirmacao = new();
        FakeLogger<EnviarRecusaHandler> recusa = new();
        var pedidoId = Guid.NewGuid();

        await new EnviarBoasVindasHandler(boasVindas).HandleAsync(
            new BoasVindasCommand("ana@fcg.com", "Ana"),
            CancellationToken.None
        );
        await new EnviarConfirmacaoHandler(confirmacao).HandleAsync(
            new ConfirmacaoCompraCommand("ana@fcg.com", "Ana", "Hades", pedidoId),
            CancellationToken.None
        );
        await new EnviarRecusaHandler(recusa).HandleAsync(
            new RecusaCompraCommand("ana@fcg.com", "Ana", "Hades", pedidoId, "Cartão recusado"),
            CancellationToken.None
        );

        boasVindas.Collector.GetSnapshot().Single().Message.Should().StartWith("[EMAIL]");
        confirmacao.Collector.GetSnapshot().Single().Message.Should().StartWith("[EMAIL]");
        recusa.Collector.GetSnapshot().Single().Message.Should().StartWith("[EMAIL]");
    }
}

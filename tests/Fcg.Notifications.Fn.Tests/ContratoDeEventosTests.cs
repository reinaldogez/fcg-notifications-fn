using Fcg.Contracts.Enums;
using Fcg.Contracts.Events;
using FluentAssertions;

namespace Fcg.Notifications.Fn.Tests;

// Vigia a junta mais frágil da cadeia: o corpo do envelope virar o tipo do contrato sem
// perder campo nem valor.
public class ContratoDeEventosTests
{
    [Fact]
    public void DeveDesserializarCriacaoDeUsuarioComTodosOsCampos()
    {
        UserCreatedEvent evt = PayloadFixture.LerEvento<UserCreatedEvent>("user-created");

        evt.UserId.Should().NotBeEmpty();
        evt.Email.Should().NotBeNullOrWhiteSpace();
        evt.Name.Should().NotBeNullOrWhiteSpace();
    }

    [Fact]
    public void DeveDesserializarPagamentoComValorMonetarioPreservado()
    {
        PaymentProcessedEvent evt = PayloadFixture.LerEvento<PaymentProcessedEvent>(
            "payment-capturado"
        );

        evt.OrderId.Should().NotBeEmpty();
        evt.UserEmail.Should().NotBeNullOrWhiteSpace();
        evt.GameName.Should().NotBeNullOrWhiteSpace();
        evt.Status.Should().BeOneOf(PaymentStatus.Approved, PaymentStatus.Rejected);
        evt.Price.Should().BeGreaterThan(0);
    }
}

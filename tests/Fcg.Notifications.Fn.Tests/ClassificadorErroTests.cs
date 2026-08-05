using Amazon.DynamoDBv2.Model;
using AWS.Lambda.Powertools.Idempotency.Exceptions;
using FluentAssertions;

namespace Fcg.Notifications.Fn.Tests;

public class ClassificadorErroTests
{
    [Theory]
    [MemberData(nameof(FalhasTemporarias))]
    public void DeveClassificarFalhasDeInfraestruturaComoTemporarias(Exception ex) =>
        ClassificadorErro.EhTransiente(ex).Should().BeTrue();

    [Theory]
    [MemberData(nameof(FalhasDefinitivas))]
    public void DeveClassificarFalhasDeContratoComoDefinitivas(Exception ex) =>
        ClassificadorErro.EhTransiente(ex).Should().BeFalse();

    [Fact]
    public void DeveTratarExcecaoDesconhecidaComoDefinitiva() =>
        ClassificadorErro.EhTransiente(new Exception("qualquer")).Should().BeFalse();

    public static TheoryData<Exception> FalhasTemporarias() =>
        [
            new TimeoutException(),
            new ProvisionedThroughputExceededException("limite"),
            new HttpRequestException("rede"),
            new IdempotencyItemAlreadyExistsException("reserva viva em outra execução"),
        ];

    public static TheoryData<Exception> FalhasDefinitivas() =>
        [
            new NotSupportedException("tipo desconhecido"),
            new System.Text.Json.JsonException("corpo malformado"),
            new InvalidOperationException("envelope invalido"),
        ];
}

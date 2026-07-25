using System.Reflection;
using FluentAssertions;

namespace Fcg.Notifications.Fn.Tests;

// Resolve a fronteira de idempotência por reflexão, e não por referência direta ao tipo,
// para que o teste continue valendo como verificação do contrato publicado pelo assembly
// de produção mesmo quando a implementação por trás da fronteira mudar.
public class FumacaTests
{
    [Fact]
    public void FronteiraDeIdempotenciaExpoeMetodoDeMarcacao()
    {
        var producao = Assembly.Load("Fcg.Notifications.Fn");

        Type? fronteira = producao.GetType("Fcg.Notifications.Fn.Abstractions.IIdempotencyStore");

        fronteira.Should().NotBeNull();

        MethodInfo? marcacao = fronteira!.GetMethod("TryMarkAsync");

        marcacao.Should().NotBeNull();
        marcacao!.ReturnType.Should().Be(typeof(Task<bool>));
        marcacao
            .GetParameters()
            .Select(p => p.ParameterType)
            .Should()
            .Equal(typeof(string), typeof(CancellationToken));
    }
}

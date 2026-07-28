using Fcg.Notifications.Fn.Abstractions;

namespace Fcg.Notifications.Fn.Tests.Idempotencia;

// Derivação unitária: fixa o contrato da fronteira sem tocar a biblioteca nem exigir
// contêiner, e mantém o dublê exercitado para uso nos testes de orquestração. O vencimento
// da reserva é obtido adiantando o relógio, e não esperando.
public sealed class ContratoEmMemoriaTests : ContratoDeIdempotencia
{
    private static readonly TimeSpan s_prazoEmAndamento = TimeSpan.FromSeconds(60);

    private DateTimeOffset _agora = DateTimeOffset.UtcNow;

    protected override IIdempotencyStore Store { get; }

    public ContratoEmMemoriaTests() =>
        Store = new IdempotencyStoreEmMemoria(() => _agora, s_prazoEmAndamento);

    protected override Task VencerReservaAsync()
    {
        _agora = _agora.Add(s_prazoEmAndamento).AddSeconds(1);

        return Task.CompletedTask;
    }
}

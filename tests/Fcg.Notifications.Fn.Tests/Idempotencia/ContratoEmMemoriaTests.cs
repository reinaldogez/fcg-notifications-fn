using Fcg.Notifications.Fn.Abstractions;

namespace Fcg.Notifications.Fn.Tests.Idempotencia;

// Derivação unitária: fixa o contrato da fronteira sem tocar a biblioteca nem exigir
// contêiner, e mantém o dublê exercitado para uso nos testes de orquestração.
public sealed class ContratoEmMemoriaTests : ContratoDeIdempotencia
{
    protected override IIdempotencyStore Store { get; } = new IdempotencyStoreEmMemoria();
}

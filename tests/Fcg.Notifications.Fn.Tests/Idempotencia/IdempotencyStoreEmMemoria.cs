using Fcg.Notifications.Fn.Abstractions;

namespace Fcg.Notifications.Fn.Tests.Idempotencia;

// Dublê da fronteira de deduplicação, com a mesma semântica de gravar-se-ausente da
// implementação real: a chave entra no conjunto apenas na primeira marcação. Serve para
// fixar o contrato sem tocar a biblioteca e para substituir a fronteira nos testes de
// orquestração. As chaves já presentes na construção contam como mensagens repetidas.
internal sealed class IdempotencyStoreEmMemoria(params string[] jaMarcadas) : IIdempotencyStore
{
    private readonly HashSet<string> _marcadas = [.. jaMarcadas];

    public Task<bool> TryMarkAsync(string messageId, CancellationToken ct) =>
        Task.FromResult(_marcadas.Add(messageId));
}

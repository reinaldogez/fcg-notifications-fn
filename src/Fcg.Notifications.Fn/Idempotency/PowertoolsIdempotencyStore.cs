using AWS.Lambda.Powertools.Idempotency.Exceptions;
using AWS.Lambda.Powertools.Idempotency.Persistence;
using Fcg.Notifications.Fn.Abstractions;

namespace Fcg.Notifications.Fn.Idempotency;

// Marca a mensagem com uma única gravação condicional: grava se não houver registro
// válido para a chave, e interpreta a falha de condição como mensagem já processada. A
// chave é o identificador da mensagem. A atomicidade fica a cargo do banco de chave-valor.
public sealed class PowertoolsIdempotencyStore(IPersistenceStore store, TimeSpan ttl)
    : IIdempotencyStore
{
    public async Task<bool> TryMarkAsync(string messageId, CancellationToken ct)
    {
        DateTimeOffset agora = DateTimeOffset.UtcNow;

        DataRecord registro = new(
            idempotencyKey: messageId,
            status: DataRecord.DataRecordStatus.COMPLETED,
            expiryTimestamp: agora.Add(ttl).ToUnixTimeSeconds(),
            responseData: null,
            payloadHash: string.Empty,
            inProgressExpiryTimestamp: null
        );

        try
        {
            await store.PutRecord(registro, agora);
            return true;
        }
        catch (IdempotencyItemAlreadyExistsException)
        {
            return false;
        }
    }
}

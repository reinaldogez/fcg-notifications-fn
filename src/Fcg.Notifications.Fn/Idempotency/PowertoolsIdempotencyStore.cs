using AWS.Lambda.Powertools.Idempotency.Exceptions;
using AWS.Lambda.Powertools.Idempotency.Persistence;
using Fcg.Notifications.Fn.Abstractions;

namespace Fcg.Notifications.Fn.Idempotency;

// Deduplicação em duas fases. A reserva é uma gravação condicional atômica: grava se não
// houver registro válido para a chave, e interpreta a falha de condição como mensagem já
// tratada. A conclusão é gravada depois do processamento, por regravação da mesma chave.
// A chave é o identificador da mensagem, e a atomicidade fica a cargo do banco.
//
// Separar as duas fases é o que permite reprocessar mensagem cujo processamento começou e
// falhou: a reserva expira sozinha e a reentrega volta a obtê-la, enquanto a marca de
// conclusão dura a janela inteira e descarta a reentrega de mensagem já processada.
public sealed class PowertoolsIdempotencyStore(
    IPersistenceStore store,
    TimeSpan ttl,
    TimeSpan prazoEmAndamento
) : IIdempotencyStore
{
    private const string ConclusaoSemRetorno = "{}";

    public async Task<bool> TryMarkAsync(string messageId, CancellationToken ct)
    {
        DateTimeOffset agora = DateTimeOffset.UtcNow;

        DataRecord registro = new(
            idempotencyKey: messageId,
            status: DataRecord.DataRecordStatus.INPROGRESS,
            expiryTimestamp: agora.Add(ttl).ToUnixTimeSeconds(),
            responseData: null,
            payloadHash: string.Empty,
            // O prazo em andamento é comparado em milissegundos, enquanto a expiração da
            // janela é comparada em segundos. Escrever este em segundos faria o registro
            // nascer vencido e qualquer entrega concorrente o sobrescreveria.
            inProgressExpiryTimestamp: agora.Add(prazoEmAndamento).ToUnixTimeMilliseconds()
        );

        try
        {
            await store.PutRecord(registro, agora);
            return true;
        }
        catch (IdempotencyItemAlreadyExistsException ex)
            when (ReservaDeOutraExecucaoAindaViva(ex.Record, agora))
        {
            // Outra execução detém a reserva e ainda está dentro do prazo. Relança para que
            // a mensagem seja reentregue: descartar aqui a perderia caso aquela execução
            // falhe, que é exatamente o que a separação em duas fases existe para evitar.
            // O prazo é curto, então a reentrega seguinte encontra a reserva vencida.
            throw;
        }
        catch (IdempotencyItemAlreadyExistsException)
        {
            return false;
        }
    }

    public async Task MarcarConclusaoAsync(string messageId, CancellationToken ct)
    {
        DateTimeOffset agora = DateTimeOffset.UtcNow;

        DataRecord registro = new(
            idempotencyKey: messageId,
            status: DataRecord.DataRecordStatus.COMPLETED,
            expiryTimestamp: agora.Add(ttl).ToUnixTimeSeconds(),
            // A regravação sempre atribui o atributo de resposta, e o banco recusa valor
            // vazio. Não há resposta a guardar aqui, porque o efeito de negócio não produz
            // retorno, então grava-se um marcador em vez de nulo.
            responseData: ConclusaoSemRetorno,
            payloadHash: string.Empty,
            // Sem prazo em andamento: a conclusão vale pela janela inteira, e deixar o
            // prazo preenchido permitiria sobrescrever a marca depois que ele vencesse.
            inProgressExpiryTimestamp: null
        );

        await store.UpdateRecord(registro);
    }

    // O registro que a gravação condicional recusou vem anexado à exceção. Só é reserva
    // viva de outra execução quando tem prazo em andamento ainda no futuro; registro sem
    // prazo, ou com prazo vencido, é tratado como conclusão anterior. Ausente quando a
    // recusa vem do cache local da biblioteca, e nesse caso vale o mesmo tratamento
    // conservador: descartar a mensagem em vez de pedir nova entrega.
    private static bool ReservaDeOutraExecucaoAindaViva(DataRecord? recusado, DateTimeOffset agora)
    {
        if (recusado?.InProgressExpiryTimestamp is not long prazo)
        {
            return false;
        }

        return recusado.Status == DataRecord.DataRecordStatus.INPROGRESS
            && prazo > agora.ToUnixTimeMilliseconds();
    }
}

using AWS.Lambda.Powertools.Idempotency.Exceptions;
using Fcg.Notifications.Fn.Abstractions;

namespace Fcg.Notifications.Fn.Tests.Idempotencia;

// Dublê da fronteira de deduplicação, com a mesma semântica de duas fases da implementação
// real: a reserva entra com prazo próprio e volta a ser obtenível quando esse prazo vence;
// a conclusão vale indefinidamente. Serve para fixar o contrato sem tocar a biblioteca e
// para substituir a fronteira nos testes de orquestração. As chaves informadas na
// construção contam como mensagens já concluídas.
//
// O relógio é injetável para que a asserção de vencimento da reserva não precise esperar
// tempo real. A implementação real não tem esse ponto de entrada porque quem avalia o
// vencimento lá é o banco, contra o relógio dele.
internal sealed class IdempotencyStoreEmMemoria : IIdempotencyStore
{
    private readonly Dictionary<string, DateTimeOffset?> _registros = [];
    private readonly Func<DateTimeOffset> _relogio;
    private readonly TimeSpan _prazoEmAndamento;

    public IdempotencyStoreEmMemoria(params string[] jaConcluidas)
        : this(null, default, jaConcluidas) { }

    public IdempotencyStoreEmMemoria(
        Func<DateTimeOffset>? relogio,
        TimeSpan prazoEmAndamento,
        params string[] jaConcluidas
    )
    {
        _relogio = relogio ?? (() => DateTimeOffset.UtcNow);
        _prazoEmAndamento =
            prazoEmAndamento == default ? TimeSpan.FromSeconds(60) : prazoEmAndamento;

        foreach (string chave in jaConcluidas)
        {
            _registros[chave] = null;
        }
    }

    // Valor nulo marca conclusão; valor preenchido é o instante em que a reserva vence.
    public Task<bool> TryMarkAsync(string messageId, CancellationToken ct)
    {
        if (_registros.TryGetValue(messageId, out DateTimeOffset? vencimento))
        {
            if (vencimento is null)
            {
                return Task.FromResult(false);
            }

            if (vencimento is DateTimeOffset prazo && prazo > _relogio())
            {
                // Reserva de outra execução ainda viva: a implementação real lança aqui, e o
                // dublê precisa divergir do mesmo jeito para que o classificador de erro seja
                // exercitado por quem consome esta fronteira em teste.
                throw new IdempotencyItemAlreadyExistsException(
                    "Reserva ainda viva em outra execução."
                );
            }
        }

        _registros[messageId] = _relogio().Add(_prazoEmAndamento);

        return Task.FromResult(true);
    }

    public Task MarcarConclusaoAsync(string messageId, CancellationToken ct)
    {
        _registros[messageId] = null;

        return Task.CompletedTask;
    }
}

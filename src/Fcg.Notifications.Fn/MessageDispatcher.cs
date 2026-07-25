using MassTransit.Serialization;

namespace Fcg.Notifications.Fn;

// Roteia a mensagem para o handler de negócio correspondente. Não conhece codificação,
// nuvem nem idempotência. Enquanto os ramos de negócio não existem, todo tipo de
// mensagem é recusado como não suportado.
public sealed class MessageDispatcher
{
    public Task DispatchAsync(MessageEnvelope envelope, CancellationToken ct) =>
        throw new NotSupportedException(
            $"Tipo de mensagem não reconhecido: {string.Join(",", envelope.MessageType ?? [])}"
        );
}

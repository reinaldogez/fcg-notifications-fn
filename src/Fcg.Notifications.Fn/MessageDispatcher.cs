using System.Text.Json;
using Fcg.Contracts.Enums;
using Fcg.Contracts.Events;
using Fcg.Notifications.Fn.Commands;
using Fcg.Notifications.Fn.Handlers;
using MassTransit.Serialization;

namespace Fcg.Notifications.Fn;

// Roteia a mensagem para o handler de negócio correspondente. Os tipos de evento vêm
// do pacote de contratos compartilhado. Não conhece codificação, nuvem nem idempotência.
public sealed class MessageDispatcher(
    EnviarBoasVindasHandler boasVindas,
    EnviarConfirmacaoHandler confirmacao,
    EnviarRecusaHandler recusa
)
{
    public async Task DispatchAsync(MessageEnvelope envelope, CancellationToken ct)
    {
        if (Corresponde(envelope, nameof(UserCreatedEvent)))
        {
            UserCreatedEvent evt = LerCorpo<UserCreatedEvent>(envelope);
            await boasVindas.HandleAsync(new BoasVindasCommand(evt.Email, evt.Name), ct);
            return;
        }

        if (Corresponde(envelope, nameof(PaymentProcessedEvent)))
        {
            PaymentProcessedEvent evt = LerCorpo<PaymentProcessedEvent>(envelope);

            switch (evt.Status)
            {
                case PaymentStatus.Approved:
                    await confirmacao.HandleAsync(
                        new ConfirmacaoCompraCommand(
                            evt.UserEmail,
                            evt.UserName,
                            evt.GameName,
                            evt.OrderId
                        ),
                        ct
                    );
                    return;

                case PaymentStatus.Rejected:
                    await recusa.HandleAsync(
                        new RecusaCompraCommand(
                            evt.UserEmail,
                            evt.UserName,
                            evt.GameName,
                            evt.OrderId,
                            evt.RejectionReason ?? "Motivo não informado"
                        ),
                        ct
                    );
                    return;

                default:
                    throw new NotSupportedException(
                        $"Status de pagamento não suportado: {evt.Status}"
                    );
            }
        }

        throw new NotSupportedException(
            $"Tipo de mensagem não reconhecido: {string.Join(",", envelope.MessageType ?? [])}"
        );
    }

    // O tipo da mensagem chega como uma lista de identificadores qualificados. Casar
    // pelo sufixo tolera mudança de espaço de nomes no produtor sem acoplar ao texto
    // completo do identificador.
    private static bool Corresponde(MessageEnvelope envelope, string nomeEvento) =>
        envelope.MessageType?.Any(t => t.EndsWith(nomeEvento, StringComparison.Ordinal)) ?? false;

    private static T LerCorpo<T>(MessageEnvelope envelope)
    {
        if (envelope.Message is not JsonElement corpo)
        {
            throw new InvalidOperationException(
                $"Corpo do envelope em formato inesperado para {typeof(T).Name}."
            );
        }

        return corpo.Deserialize<T>(SystemTextJsonMessageSerializer.Options)
            ?? throw new InvalidOperationException($"Corpo nulo para {typeof(T).Name}.");
    }
}

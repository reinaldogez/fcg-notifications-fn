using System.Text.Json;
using MassTransit.Serialization;

namespace Fcg.Notifications.Fn;

// Decodifica o corpo recebido e devolve o envelope tipado. Reutiliza as opções de
// serialização da própria biblioteca de mensageria, que já tratam a convenção de
// nomes, valores monetários transportados como texto e os demais conversores usados
// pelo produtor das mensagens.
public static class EnvelopeParser
{
    public static MessageEnvelope Parse(string base64Body)
    {
        byte[] bytes = Convert.FromBase64String(base64Body);

        return JsonSerializer.Deserialize<MessageEnvelope>(
                bytes,
                SystemTextJsonMessageSerializer.Options
            ) ?? throw new InvalidOperationException("Envelope nulo após desserialização.");
    }
}

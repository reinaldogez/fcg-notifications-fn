using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Fcg.Contracts.Enums;
using MassTransit.Serialization;

namespace Fcg.Notifications.Fn.Tests;

// Lê a amostra do gatilho copiada para o diretório de saída, para que a decodificação
// seja exercitada contra o payload de fio e não contra um documento escrito à mão.
internal static class PayloadFixture
{
    private const string UrnPagamento = "urn:message:Fcg.Contracts.Events:PaymentProcessedEvent";

    public static string PrimeiraMensagemBase64()
    {
        using var documento = JsonDocument.Parse(File.ReadAllText(Caminho()));

        JsonElement porFila = documento.RootElement.GetProperty("rmqMessagesByQueue");
        JsonElement primeiraFila = porFila.EnumerateObject().First().Value;
        JsonElement primeiraMensagem = primeiraFila.EnumerateArray().First();

        return primeiraMensagem.GetProperty("data").GetString()
            ?? throw new InvalidOperationException("Campo de dado vazio na amostra.");
    }

    // O caso de criação de usuário sai da amostra capturada. Os dois casos de pagamento
    // são montados aqui porque a amostra não contém nenhum evento de pagamento; eles
    // provam roteamento, não fidelidade de fio.
    public static MessageEnvelope Envelope(string caso) =>
        caso switch
        {
            "user-created" => EnvelopeParser.Parse(PrimeiraMensagemBase64()),
            "payment-approved" => Sintetizar(
                UrnPagamento,
                CorpoDePagamento(PaymentStatus.Approved, null)
            ),
            "payment-rejected" => Sintetizar(
                UrnPagamento,
                CorpoDePagamento(PaymentStatus.Rejected, "Cartão recusado")
            ),
            _ => throw new ArgumentOutOfRangeException(
                nameof(caso),
                caso,
                "Caso de envelope não previsto."
            ),
        };

    public static MessageEnvelope EnvelopeComTipo(string urn) => Sintetizar(urn, new JsonObject());

    private static JsonObject CorpoDePagamento(PaymentStatus status, string? motivo) =>
        new()
        {
            ["eventVersion"] = 1,
            ["occurredAt"] = DateTimeOffset.UtcNow.ToString("O"),
            ["paymentId"] = Guid.NewGuid().ToString(),
            ["orderId"] = Guid.NewGuid().ToString(),
            ["userEmail"] = "ana@fcg.com",
            ["userName"] = "Ana",
            ["gameId"] = Guid.NewGuid().ToString(),
            ["gameName"] = "Hades",
            // o produtor transporta valor monetário como texto, e é assim que a leitura
            // precisa aceitá-lo
            ["price"] = "199.90",
            ["status"] = (int)status,
            ["rejectionReason"] = motivo,
        };

    // Passa pelo mesmo decodificador da produção, para que o envelope montado chegue ao
    // roteador pelo caminho que uma mensagem real percorreria.
    private static MessageEnvelope Sintetizar(string urnTipo, JsonObject corpo)
    {
        JsonObject envelope = new()
        {
            ["messageId"] = Guid.NewGuid().ToString(),
            ["conversationId"] = Guid.NewGuid().ToString(),
            ["sourceAddress"] = "rabbitmqs://broker/fcg-payments",
            ["destinationAddress"] = "rabbitmqs://broker/payment-processed",
            ["messageType"] = new JsonArray(urnTipo),
            ["message"] = corpo,
            ["sentTime"] = DateTimeOffset.UtcNow.ToString("O"),
        };

        byte[] bytes = Encoding.UTF8.GetBytes(envelope.ToJsonString());

        return EnvelopeParser.Parse(Convert.ToBase64String(bytes));
    }

    private static string Caminho() => Path.Combine("Fixtures", "payload-esm-real.json");
}

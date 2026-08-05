namespace Fcg.Notifications.Fn;

// Separa falhas que valem nova tentativa das que não melhoram com repetição.
internal static class ClassificadorErro
{
    public static bool EhTransiente(Exception ex) =>
        ex switch
        {
            // Infraestrutura: rede, limite de capacidade, tempo esgotado.
            TimeoutException => true,
            Amazon.DynamoDBv2.Model.ProvisionedThroughputExceededException => true,
            HttpRequestException => true,

            // Reserva de deduplicação ainda viva em outra execução: relançada de propósito
            // para que o broker reentregue depois que o prazo da reserva vencer.
            AWS.Lambda.Powertools.Idempotency.Exceptions.IdempotencyItemAlreadyExistsException =>
                true,

            // Determinísticas: contrato violado ou dado malformado. Repetir produz o
            // mesmo erro.
            NotSupportedException => false,
            System.Text.Json.JsonException => false,
            InvalidOperationException => false,

            // Padrão conservador: trata o desconhecido como definitivo para evitar um
            // ciclo infinito de reentregas.
            _ => false,
        };
}

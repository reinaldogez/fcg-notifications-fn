namespace Fcg.Notifications.Fn.Abstractions;

/// <summary>
/// Porta de idempotência em duas fases: reserva a mensagem antes do processamento e a
/// promove a concluída depois, para descartar redeliveries do broker sem descartar
/// mensagem que começou a ser processada e não terminou.
/// </summary>
public interface IIdempotencyStore
{
    /// <summary>
    /// Reserva a mensagem de forma atômica, gravando estado em andamento com prazo próprio.
    /// </summary>
    /// <param name="messageId">Identificador único da mensagem (<c>MessageId</c>).</param>
    /// <param name="ct">Token de cancelamento.</param>
    /// <returns>
    /// <see langword="true"/> = reservada agora (<b>deve processar e depois concluir</b>);
    /// <see langword="false"/> = já concluída antes (redelivery — <b>deve pular</b>).
    /// </returns>
    /// <remarks>
    /// Uma reserva que expira sem promoção volta a ser obtenível: é o que faz a mensagem
    /// relançada por falha temporária ser reprocessada na reentrega, em vez de descartada.
    /// Lança se o store estiver indisponível (postura "dependência dura"): a exceção sobe e
    /// o transporte faz NACK/redelivery, em vez de processar às cegas. Lança também quando
    /// outra execução detém a reserva e ainda está dentro do prazo, porque descartar
    /// perderia a mensagem se aquela execução falhar.
    /// </remarks>
    Task<bool> TryMarkAsync(string messageId, CancellationToken ct);

    /// <summary>
    /// Promove uma reserva a concluída, encerrando a janela em que a mensagem poderia ser
    /// reprocessada. Chamada apenas depois do processamento bem-sucedido.
    /// </summary>
    /// <param name="messageId">Identificador único da mensagem (<c>MessageId</c>).</param>
    /// <param name="ct">Token de cancelamento.</param>
    Task MarcarConclusaoAsync(string messageId, CancellationToken ct);
}

namespace Fcg.Notifications.Fn.Commands;

public record RecusaCompraCommand(
    string Email,
    string Nome,
    string NomeJogo,
    Guid PedidoId,
    string Motivo
);

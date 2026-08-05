namespace Fcg.Notifications.Fn.Commands;

public record ConfirmacaoCompraCommand(string Email, string Nome, string NomeJogo, Guid PedidoId);

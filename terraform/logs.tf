# Grupo de registros criado explicitamente para controlar a retenção. Se a função o
# criasse sozinha, a retenção nasceria indefinida.
resource "aws_cloudwatch_log_group" "fn" {
  name              = "/aws/lambda/${var.function_name}"
  retention_in_days = var.log_retention_days
}

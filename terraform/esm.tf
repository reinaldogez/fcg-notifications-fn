# Dois mapeamentos apontam para a mesma função, um por fila. A distinção entre os dois
# tipos de evento acontece dentro do código, pelo tipo declarado no envelope. As filas
# são criadas pelo script de topologia; aqui são apenas referenciadas pelo nome.
#
# O lote de dez reduz o impacto de uma mensagem problemática e facilita observar o
# comportamento em falha; é ponto de ajuste na primeira aplicação, à luz da medição.
#
# As filas vivem no domínio virtual padrão, então nenhum bloco de acesso adicional é
# declarado. Se a topologia passar a usar domínio nomeado, cada mapeamento precisa de um
# bloco de acesso indicando o domínio.

resource "aws_lambda_event_source_mapping" "user_created" {
  event_source_arn = data.aws_mq_broker.principal.arn
  function_name    = aws_lambda_function.fn.arn
  queues           = [var.queue_user_created]
  batch_size       = 10
  enabled          = true

  source_access_configuration {
    type = "BASIC_AUTH"
    uri  = data.aws_secretsmanager_secret.broker.arn
  }
}

resource "aws_lambda_event_source_mapping" "payment_processed" {
  event_source_arn = data.aws_mq_broker.principal.arn
  function_name    = aws_lambda_function.fn.arn
  queues           = [var.queue_payment_processed]
  batch_size       = 10
  enabled          = true

  source_access_configuration {
    type = "BASIC_AUTH"
    uri  = data.aws_secretsmanager_secret.broker.arn
  }
}

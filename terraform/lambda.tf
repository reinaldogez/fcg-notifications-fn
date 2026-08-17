# O broker é resolvido pelo nome, sem identificador fixo e sem leitura do estado de
# outra frente.
data "aws_mq_broker" "principal" {
  broker_name = var.broker_name
}

# Nenhum bloco de rede é declarado: quem alcança o broker é o serviço de integração, e
# colocar a função na rede privada só acrescentaria tempo de inicialização. É ponto de
# ajuste na primeira aplicação — se a integração exigir o contrário, entram as sub-redes
# privadas e o grupo de segurança do broker.
resource "aws_lambda_function" "fn" {
  function_name = var.function_name
  role          = aws_iam_role.lambda.arn

  runtime = "dotnet10"
  handler = "Fcg.Notifications.Fn::Fcg.Notifications.Fn.Function::HandleAsync"

  filename = var.package_path

  # A soma vem do disparador do empacotamento, e não do arquivo em disco. Ler o arquivo
  # aqui mediria o pacote antigo: as expressões do plano são avaliadas antes de qualquer
  # recurso ser criado, então o valor seria o de antes do empacotamento desta aplicação.
  # Vindo do disparador, a soma muda junto com as fontes, que é o que decide se a função
  # precisa de código novo.
  source_code_hash = terraform_data.package.output

  memory_size = var.memory_size
  timeout     = 30

  # Limite baixo de execuções simultâneas protege o orçamento e o broker. Contas com
  # teto de concorrência no piso não permitem reserva alguma, porque a plataforma exige
  # manter um mínimo não reservado: nesse caso o valor negativo desliga a reserva e o
  # próprio teto da conta faz o papel de limite.
  reserved_concurrent_executions = var.reserved_concurrency

  environment {
    variables = {
      IDEMPOTENCY_TABLE_NAME  = aws_dynamodb_table.idempotency.name
      IDEMPOTENCY_TTL_HOURS   = tostring(var.idempotency_ttl_hours)
      POWERTOOLS_SERVICE_NAME = var.function_name
    }
  }

  depends_on = [
    aws_iam_role_policy.lambda,
    aws_cloudwatch_log_group.fn,
  ]
}

# Papel de execução da função. A política gerenciada citada na documentação oficial
# para brokers de mensagem não existe de fato, então a política é declarada em linha
# com o mínimo necessário.
resource "aws_iam_role" "lambda" {
  name = "${var.function_name}-exec"

  assume_role_policy = jsonencode({
    Version = "2012-10-17"
    Statement = [
      {
        Effect    = "Allow"
        Action    = "sts:AssumeRole"
        Principal = { Service = "lambda.amazonaws.com" }
      }
    ]
  })
}

resource "aws_iam_role_policy" "lambda" {
  name = "${var.function_name}-inline"
  role = aws_iam_role.lambda.id

  policy = jsonencode({
    Version = "2012-10-17"
    Statement = [
      {
        Sid      = "Registros"
        Effect   = "Allow"
        Action   = ["logs:CreateLogStream", "logs:PutLogEvents"]
        Resource = "${aws_cloudwatch_log_group.fn.arn}:*"
      },
      {
        Sid      = "Deduplicacao"
        Effect   = "Allow"
        Action   = ["dynamodb:PutItem", "dynamodb:GetItem", "dynamodb:UpdateItem"]
        Resource = aws_dynamodb_table.idempotency.arn
      },
      {
        Sid      = "CredencialDoBroker"
        Effect   = "Allow"
        Action   = ["secretsmanager:GetSecretValue"]
        Resource = data.aws_secretsmanager_secret.broker.arn
      },
      {
        Sid      = "DescobertaDoBroker"
        Effect   = "Allow"
        Action   = ["mq:DescribeBroker"]
        Resource = data.aws_mq_broker.principal.arn
      },
      {
        # Necessário quando o broker fica em rede privada, porque a integração cria
        # interfaces de rede para alcançá-lo. Estas ações não aceitam recurso específico.
        # Conjunto nunca exercido contra broker privado: é ponto de ajuste na primeira
        # aplicação, acrescentando a ação que a mensagem de erro real apontar.
        Sid    = "InterfacesDeRede"
        Effect = "Allow"
        Action = [
          "ec2:CreateNetworkInterface",
          "ec2:DescribeNetworkInterfaces",
          "ec2:DeleteNetworkInterface",
          "ec2:DescribeVpcs",
          "ec2:DescribeSubnets",
          "ec2:DescribeSecurityGroups",
        ]
        Resource = "*"
      },
    ]
  })
}

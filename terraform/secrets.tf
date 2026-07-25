# O segredo é criado pela frente responsável pelo broker; aqui ele é apenas consultado.
# Quem o lê em tempo de execução é o serviço de integração, não o código da função.
data "aws_secretsmanager_secret" "broker" {
  arn = var.broker_secret_arn
}

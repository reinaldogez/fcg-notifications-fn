# Tabela usada para deduplicar mensagens. O formato dos atributos segue o que a
# biblioteca de utilidades espera do armazenamento sobre o banco de chave-valor.
resource "aws_dynamodb_table" "idempotency" {
  name         = "${var.function_name}-idempotency"
  billing_mode = "PAY_PER_REQUEST"
  hash_key     = "id"

  attribute {
    name = "id"
    type = "S"
  }

  ttl {
    attribute_name = "expiration"
    enabled        = true
  }

  tags = {
    projeto = "fcg"
  }
}

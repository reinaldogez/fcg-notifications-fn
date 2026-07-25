output "function_arn" {
  description = "Identificador da função."
  value       = aws_lambda_function.fn.arn
}

output "function_name" {
  description = "Nome da função."
  value       = aws_lambda_function.fn.function_name
}

output "log_group_name" {
  description = "Grupo de registros, usado na demonstração."
  value       = aws_cloudwatch_log_group.fn.name
}

output "dynamodb_table_name" {
  description = "Tabela de deduplicação."
  value       = aws_dynamodb_table.idempotency.name
}

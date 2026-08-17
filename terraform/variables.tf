variable "aws_region" {
  description = "Região onde todos os recursos são criados."
  type        = string
  default     = "us-east-1"
}

variable "function_name" {
  description = "Nome da função e raiz do grupo de logs."
  type        = string
  default     = "fcg-notifications-fn"
}

variable "broker_name" {
  description = "Nome do broker de mensagens, resolvido por consulta e não por identificador fixo."
  type        = string
}

variable "queue_user_created" {
  description = "Fila de eventos de criação de usuário. Criada pelo script de topologia."
  type        = string
  default     = "user-created.fcg-notifications-fn"
}

variable "queue_payment_processed" {
  description = "Fila de eventos de pagamento processado. Criada pelo script de topologia."
  type        = string
  default     = "payment-processed.fcg-notifications-fn"
}

variable "broker_secret_arn" {
  description = "Identificador do segredo com usuário e senha nativos do broker."
  type        = string
}

# Sem valor padrão de propósito. O caminho aponta para um artefato de build, e um padrão
# faria o plano fechar verde sobre um pacote antigo esquecido no disco, republicando nada.
# Sem padrão, quem não empacotou recebe erro de variável ausente antes de aplicar.
variable "package_path" {
  description = "Caminho do pacote compactado gerado pelo empacotamento, relativo ao diretório de infraestrutura."
  type        = string
}

# Ponto de ajuste na primeira aplicação: o valor inicial é o mínimo da plataforma e sobe
# conforme a medição de tempo de inicialização e de execução.
variable "memory_size" {
  description = "Memória da função. Inicia baixa e sobe conforme medição."
  type        = number
  default     = 128
}

# Menos um desliga a reserva e deixa a função usar o pool não reservado da conta. É o
# valor exigido onde o teto de concorrência está no piso, porque qualquer reserva
# derrubaria o mínimo não reservado que a plataforma protege.
variable "reserved_concurrency" {
  description = "Execuções simultâneas reservadas. Menos um desliga a reserva."
  type        = number
  default     = -1
}

variable "log_retention_days" {
  description = "Dias de retenção dos registros."
  type        = number
  default     = 14
}

variable "idempotency_ttl_hours" {
  description = "Janela de deduplicação refletida na expiração dos itens."
  type        = number
  default     = 24
}

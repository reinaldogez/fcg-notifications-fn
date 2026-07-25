terraform {
  required_version = ">= 1.9"

  required_providers {
    aws = {
      source = "hashicorp/aws"
      # O identificador de runtime do .NET 10 só é aceito a partir da versão do
      # provedor que incorporou esse suporte. Versões anteriores rejeitam ainda na
      # validação, antes de qualquer chamada remota.
      version = ">= 6.0"
    }
  }
}

provider "aws" {
  region = var.aws_region
}

# O empacotamento é declarado como recurso porque a função lê o pacote por caminho, e um
# caminho não carrega a informação de estar atualizado. Sem este recurso, aplicar depois de
# mudar código republica nada: o conteúdo do arquivo em disco não mudou, então a soma que
# alimenta a função também não, e o plano fecha sem alteração alguma.
#
# O disparador observa as fontes, não o pacote. Assim o pacote é reconstruído quando o
# código muda, e não quando alguém se lembra de reconstruí-lo.
locals {
  raiz = "${path.module}/.."

  # O empacotador roda na raiz e a função lê a partir do diretório de infraestrutura, então
  # o mesmo pacote tem dois caminhos relativos. Um deles é derivado do outro, e não
  # declarado à parte: duas variáveis para um só arquivo é justamente como as duas pontas
  # divergem sem ninguém notar.
  pacote_desde_raiz = replace(var.package_path, "../", "")

  # Arquivos de código e o projeto. O projeto entra porque mudança de dependência ou de
  # alvo altera o pacote sem alterar nenhuma linha de código.
  #
  # Os diretórios de saída de compilação ficam fora. Eles contêm código gerado que muda a
  # cada compilação, o que faria a soma mudar a cada aplicação e republicar a função sem
  # código novo. Pior: só existem depois de uma compilação, então incluí-los faria a soma
  # depender de ter compilado antes, com valor diferente em máquina limpa.
  fontes = [
    for f in fileset("${local.raiz}/src", "**/*.{cs,csproj}") :
    "${local.raiz}/src/${f}"
    if !startswith(f, "obj/") && !startswith(f, "bin/") &&
    !strcontains(f, "/obj/") && !strcontains(f, "/bin/")
  ]

  # Soma do conteúdo de cada fonte, e não data de modificação: reordenar ou tocar arquivo
  # sem alterar conteúdo não deve reempacotar, e conteúdo alterado deve reempacotar mesmo
  # que a data não avance. A lista de nomes entra na soma para que renomear ou remover
  # arquivo também conte como mudança.
  soma_fontes = sha256(join("", concat(
    sort(local.fontes),
    [for f in sort(local.fontes) : filesha256(f)],
  )))
}

resource "terraform_data" "package" {
  triggers_replace = local.soma_fontes

  # A entrada atravessa o recurso e sai em output, que é o que a função consome como soma
  # do código. Passa a valer só depois do empacotamento, porque o recurso precisa ser
  # criado para ter saída.
  input = local.soma_fontes

  # O empacotador escreve o pacote no caminho que a função lê. Divergir os dois faz a
  # função ler um pacote que este comando não escreveu.
  provisioner "local-exec" {
    working_dir = local.raiz
    command     = "dotnet lambda package -pl src/Fcg.Notifications.Fn -o ${local.pacote_desde_raiz} -c Release"
  }
}

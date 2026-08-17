# fcg-notifications-fn

Função serverless que consome eventos de notificação a partir das filas do broker de
mensagens e dispara o efeito correspondente a cada evento: boas-vindas na criação de
usuário, confirmação em pagamento aprovado, recusa em pagamento recusado.

O gatilho entrega as mensagens em lote, agrupadas por fila. Cada mensagem carrega o
envelope da biblioteca de mensageria codificado em base64; a função decodifica o
envelope, deduplica pelo identificador da mensagem e roteia pelo tipo declarado.

A deduplicação acontece em duas fases: a mensagem é reservada antes do despacho e
promovida a concluída depois dele. É o que permite distinguir mensagem já processada,
que deve ser descartada na reentrega, de mensagem iniciada e não concluída, que deve ser
reprocessada.

A política de erro trata falha temporária e falha definitiva de formas opostas: a
temporária é relançada, para que o broker reentregue a mensagem; a definitiva é
registrada e absorvida, para que uma mensagem problemática não impeça o processamento
das demais do lote.

## Estrutura

- `src/Fcg.Notifications.Fn` — código da função.
- `tests/Fcg.Notifications.Fn.Tests` — suíte local, sem nuvem e sem broker.
- `terraform/` — infraestrutura declarada.

## Pré-requisitos

| Ferramenta | Exigida para |
|---|---|
| SDK do .NET 10 | Compilar, testar e empacotar. |
| `Amazon.Lambda.Tools` | Empacotar, e também aplicar a infraestrutura. |
| Motor de contêiner | Uma das derivações do contrato de deduplicação. |
| Terraform 1.9 ou superior | Aplicar a infraestrutura. |
| Credencial do feed privado de pacotes | Restaurar dependências. |

O SDK não traz a ferramenta de empacotamento. Ela é instalada à parte, no nível do usuário:

```bash
dotnet tool install -g Amazon.Lambda.Tools
```

A exigência dela ao aplicar não é óbvia: a infraestrutura declara o empacotamento e chama
essa ferramenta durante a aplicação, então uma máquina que só tenha o Terraform falha no
meio da aplicação, e não na validação. Vale conferir antes de aplicar de uma máquina nova:

```bash
dotnet lambda --help
```

## Compilar

```bash
dotnet restore
dotnet build
```

O feed privado de pacotes exige credencial configurada no nível de usuário da máquina.

## Verificar estilo

```bash
dotnet format style --verify-no-changes
```

O formatador roda no build local e formata os arquivos; na integração contínua ele
apenas verifica e quebra o build quando encontra arquivo não formatado.

## Testar

```bash
dotnet test
```

A suíte não exige nuvem nem broker, mas uma das derivações do contrato de deduplicação
sobe um contêiner com o banco de chave-valor local. Sem motor de contêiner disponível,
esse teste falha.

## Variáveis de ambiente

Lidas pela composição em tempo de execução:

| Variável | Obrigatória | Efeito |
|---|---|---|
| `IDEMPOTENCY_TABLE_NAME` | sim | Tabela de deduplicação. Sem ela a composição falha na inicialização, porque seguir sem tabela significaria seguir sem deduplicar. |
| `IDEMPOTENCY_TTL_HOURS` | não | Janela de deduplicação. Cai para 24 horas quando ausente ou ilegível. |
| `POWERTOOLS_SERVICE_NAME` | não | Lida pela biblioteca de log, não por código deste repositório. |

## Empacotar

```bash
dotnet lambda package -pl src/Fcg.Notifications.Fn -o publish/function.zip -c Release
```

Exige a ferramenta de empacotamento dos pré-requisitos. Sem ela o comando falha como
inexistente, e não como falha de empacotamento. O compactado
sai com todos os assemblies na raiz, sem subdiretório — é o layout que o runtime gerenciado
exige para resolver o handler.

A alternativa `dotnet publish -c Release -o publish` seguida de compactação manual do
diretório produz um pacote equivalente, e serve quando a ferramenta não está disponível.

Empacotar à mão não é passo obrigatório antes de aplicar: a infraestrutura declara o
empacotamento e o dispara sozinha quando o código mudou. O comando acima serve para
conferir que o código empacota sem precisar de credencial da nuvem.

## Aplicar

```bash
cd terraform
terraform init
terraform apply
```

O empacotamento faz parte do plano. O disparador observa as somas dos arquivos de código e
do projeto: quando alguma muda, o pacote é reconstruído durante a aplicação e a função
recebe o código novo; quando nenhuma muda, não há o que reconstruir nem o que publicar.

Por isso aplicar exige o SDK, a ferramenta de empacotamento e o código-fonte na máquina, e
não só o Terraform: a aplicação compila o projeto. A árvore precisa estar completa, porque o
disparador lê `src/` a partir do diretório de infraestrutura — um checkout que traga apenas
`terraform/` calcula soma vazia e não acha o projeto para empacotar.

O caminho do pacote é declarado em `package_path`, sem valor padrão. A variável é obrigatória
de propósito: um padrão apontando para artefato de build deixaria a aplicação seguir sobre um
pacote antigo esquecido no disco e reportar que não havia nada a mudar.

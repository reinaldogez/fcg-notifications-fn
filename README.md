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

## Visão geral

```mermaid
flowchart LR
    subgraph externo["Fora deste repositório"]
        broker["Amazon MQ<br/>broker RabbitMQ"]
        q1["fila<br/>user-created"]
        q2["fila<br/>payment-processed"]
        segredo["Secrets Manager<br/>credencial nativa"]
    end

    subgraph repo["Declarado neste repositório"]
        esm1["Event Source Mapping<br/>fila → função"]
        esm2["Event Source Mapping<br/>fila → função"]
        fn["Lambda<br/>dotnet10"]
        papel["Papel de execução<br/>logs, dynamodb,<br/>secretsmanager, mq"]
        tabela[("DynamoDB<br/>deduplicação, TTL")]
        logs["CloudWatch Logs<br/>retenção de 14 dias"]
    end

    subgraph codigo["Dentro da função"]
        rot{"roteamento<br/>pelo tipo do envelope"}
        h1["boas-vindas"]
        h2["confirmação"]
        h3["recusa"]
    end

    broker --- q1
    broker --- q2
    q1 --> esm1
    q2 --> esm2
    segredo -.->|"lê a credencial"| esm1
    segredo -.->|"lê a credencial"| esm2
    esm1 --> fn
    esm2 --> fn
    papel -.->|"concede"| fn
    fn <-->|"reserva e conclui"| tabela
    fn --> logs
    fn --> rot
    rot --> h1
    rot --> h2
    rot --> h3
```

O broker, as filas e o segredo são consultados, não criados aqui. São dois mapeamentos de
origem de evento, um por fila, apontando para a mesma função: a distinção entre os tipos de
evento acontece dentro do código, pelo tipo declarado no envelope, e não na infraestrutura.
Quem alcança o broker é o serviço de integração, que lê a credencial do segredo por conta
própria — a função nunca vê essa credencial.

Cada mapeamento entrega no máximo dez mensagens por invocação. É um teto, não uma cota: com
a fila vazia a invocação chega com uma mensagem só, e a função itera de qualquer forma
porque o contrato da raiz é de lista. O teto é baixo porque uma falha temporária relança o
lote inteiro: as mensagens já processadas antes da que falhou voltam junto e são descartadas
pela deduplicação, então lote grande multiplica esse trabalho perdido por causa de uma única
mensagem.

O papel de execução carrega a política escrita em linha, e não uma gerenciada, porque a
política gerenciada que a documentação indica para brokers de mensagem não existe. As
permissões são escritas uma a uma: escrever registros no grupo, as três operações da tabela
de deduplicação, ler o segredo e descrever o broker. Há ainda um conjunto de ações de rede,
exigido apenas quando o broker fica em rede privada, que segue não exercido.

## Estrutura

- `src/Fcg.Notifications.Fn` — código da função.
- `tests/Fcg.Notifications.Fn.Tests` — suíte local, sem nuvem e sem broker.
- `terraform/` — infraestrutura declarada.
- `.github/workflows/` — automação de integração.

## Pré-requisitos

| Ferramenta | Exigida para |
|---|---|
| SDK do .NET 10 | Compilar, testar e empacotar. |
| `Amazon.Lambda.Tools` | Empacotar, e também aplicar a infraestrutura. |
| Motor de contêiner | Uma das derivações do contrato de deduplicação. |
| Terraform 1.15.8 | Aplicar a infraestrutura e verificar a formatação dela. |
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

A versão do Terraform é fixada, e não uma faixa mínima: a declaração aceita 1.9 ou
superior, mas a forma canônica do formatador muda entre versões, então uma máquina
com versão diferente formata a infraestrutura de um jeito que a integração recusa.

## Compilar

```bash
dotnet restore
dotnet build
```

O feed privado de pacotes exige credencial configurada no nível de usuário da máquina.

## Verificar

Os três comandos que a integração executa, na mesma ordem:

```bash
dotnet format style --verify-no-changes
dotnet test
terraform fmt -check -recursive terraform/
```

O formatador roda no build local e formata os arquivos; na integração contínua ele
apenas verifica e quebra o build quando encontra arquivo não formatado.

A formatação da infraestrutura não tem essa contrapartida: nada a corrige durante o
build, então uma mudança em `.tf` só é acusada na verificação. `terraform fmt -recursive
terraform/`, sem o modo de conferência, corrige no lugar.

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

Três variáveis não têm valor padrão, e nenhum plano fecha sem as três:

| Variável | Valor |
|---|---|
| `package_path` | Caminho do pacote, relativo ao diretório de infraestrutura. |
| `broker_name` | Nome do broker de mensagens. |
| `broker_secret_arn` | Identificador do segredo com a credencial nativa do broker. |

`package_path` é obrigatória de propósito: um padrão apontando para artefato de build
deixaria a aplicação seguir sobre um pacote antigo esquecido no disco e reportar que não
havia nada a mudar.

As outras duas apontam para recursos que a aplicação **consulta e não cria**. O broker é
resolvido pelo nome, e o segredo pelo identificador: os dois precisam já existir na conta,
e a consulta falha enquanto não existirem. Criá-los não pertence a este repositório.

Os valores vivem em `terraform.tfvars`, que não é versionado porque carrega o identificador
do segredo. Um clone novo não tem esse arquivo e para na primeira variável ausente, antes
de qualquer chamada remota — escrevê-lo é o primeiro passo numa máquina nova.

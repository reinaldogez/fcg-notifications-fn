# fcg-notifications-fn

Função serverless que consome eventos de notificação a partir das filas do broker de
mensagens e dispara o efeito correspondente a cada evento: boas-vindas na criação de
usuário, confirmação em pagamento aprovado, recusa em pagamento recusado.

O gatilho entrega as mensagens em lote, agrupadas por fila. Cada mensagem carrega o
envelope da biblioteca de mensageria codificado em base64; a função decodifica o
envelope, deduplica pelo identificador da mensagem e roteia pelo tipo declarado.

## Estrutura

- `src/Fcg.Notifications.Fn` — código da função.
- `tests/Fcg.Notifications.Fn.Tests` — suíte local, sem nuvem e sem broker.
- `terraform/` — infraestrutura declarada.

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

## Empacotar

```bash
dotnet publish src/Fcg.Notifications.Fn -c Release -o publish
```

O pacote é entregue como zip do diretório de publicação, com runtime gerenciado.

using Amazon.DynamoDBv2;
using Amazon.DynamoDBv2.Model;
using Amazon.Runtime;
using AWS.Lambda.Powertools.Idempotency.Persistence;
using DotNet.Testcontainers.Builders;
using DotNet.Testcontainers.Configurations;
using DotNet.Testcontainers.Containers;
using Fcg.Notifications.Fn.Abstractions;
using Fcg.Notifications.Fn.Idempotency;

namespace Fcg.Notifications.Fn.Tests.Idempotencia;

// Derivação de integração: as mesmas asserções do contrato, decididas pela gravação
// condicional real do banco de chave-valor em contêiner, e não por um dublê. É o que
// prova que a captura da falha de condição corresponde ao que a biblioteca lança.
public sealed class ContratoSobreBancoLocalTests : ContratoDeIdempotencia, IAsyncLifetime
{
    private const string ImagemDoBanco = "amazon/dynamodb-local:latest";
    private const string NomeDaTabela = "idempotencia-teste";
    private const string AtributoDeChave = "id";
    private const string AtributoDeExpiracao = "expiration";
    private const int PortaDoBanco = 8000;

    // Quem avalia o vencimento da reserva é o banco, contra o relógio do servidor, então
    // aqui a espera é real e o prazo precisa ser curto. Na produção ele é maior que o tempo
    // máximo de execução; o valor não altera o comportamento sob prova, só a duração dela.
    private static readonly TimeSpan s_prazoEmAndamento = TimeSpan.FromSeconds(2);

    private readonly IContainer _container = new ContainerBuilder(ImagemDoBanco)
        .WithPortBinding(PortaDoBanco, true)
        // A espera é pela porta publicada no host, e não pela porta interna: a imagem do
        // banco local não traz ferramenta de shell para sondar a porta de dentro.
        .WithWaitStrategy(Wait.ForUnixContainer().UntilExternalTcpPortIsAvailable(PortaDoBanco))
        .Build();

    private AmazonDynamoDBClient? _cliente;
    private IIdempotencyStore? _store;

    protected override IIdempotencyStore Store =>
        _store ?? throw new InvalidOperationException("Armazenamento ainda não inicializado.");

    // A folga sobre o prazo cobre a diferença de relógio entre o processo de teste e o
    // contêiner, que é quem decide o vencimento.
    protected override Task VencerReservaAsync() =>
        Task.Delay(s_prazoEmAndamento.Add(TimeSpan.FromSeconds(1)));

    public async Task InitializeAsync()
    {
        await _container.StartAsync();

        // O banco local não valida credencial, mas o cliente exige uma para assinar a
        // requisição, e a região precisa estar definida para compor a assinatura.
        _cliente = new AmazonDynamoDBClient(
            new BasicAWSCredentials("local", "local"),
            new AmazonDynamoDBConfig
            {
                ServiceURL =
                    $"http://{_container.Hostname}:{_container.GetMappedPublicPort(PortaDoBanco)}",
                AuthenticationRegion = "us-east-1",
            }
        );

        await CriarTabelaAsync(_cliente);

        // Os nomes de atributo padrão da biblioteca coincidem com os declarados na tabela,
        // então o construtor auxiliar recebe apenas nome da tabela e cliente.
        DynamoDBPersistenceStore persistencia = new DynamoDBPersistenceStoreBuilder()
            .WithTableName(NomeDaTabela)
            .WithDynamoDBClient(_cliente)
            .Build();

        _store = new PowertoolsIdempotencyStore(
            persistencia,
            TimeSpan.FromHours(24),
            s_prazoEmAndamento
        );
    }

    public async Task DisposeAsync()
    {
        _cliente?.Dispose();

        await _container.DisposeAsync();
    }

    private static async Task CriarTabelaAsync(AmazonDynamoDBClient cliente)
    {
        await cliente.CreateTableAsync(
            new CreateTableRequest
            {
                TableName = NomeDaTabela,
                KeySchema = [new KeySchemaElement(AtributoDeChave, KeyType.HASH)],
                AttributeDefinitions =
                [
                    new AttributeDefinition(AtributoDeChave, ScalarAttributeType.S),
                ],
                BillingMode = BillingMode.PAY_PER_REQUEST,
            }
        );

        await cliente.UpdateTimeToLiveAsync(
            new UpdateTimeToLiveRequest
            {
                TableName = NomeDaTabela,
                TimeToLiveSpecification = new TimeToLiveSpecification
                {
                    AttributeName = AtributoDeExpiracao,
                    Enabled = true,
                },
            }
        );
    }
}

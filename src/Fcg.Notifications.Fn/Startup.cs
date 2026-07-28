using System.Globalization;
using Amazon.DynamoDBv2;
using AWS.Lambda.Powertools.Idempotency.Persistence;
using AWS.Lambda.Powertools.Logging;
using Fcg.Notifications.Fn.Abstractions;
using Fcg.Notifications.Fn.Handlers;
using Fcg.Notifications.Fn.Idempotency;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Fcg.Notifications.Fn;

// Raiz de composição. Liga os handlers de negócio, o roteador e a fronteira de
// deduplicação, e é montada uma única vez por instância de execução.
internal static class Startup
{
    private const string VariavelTabela = "IDEMPOTENCY_TABLE_NAME";
    private const string VariavelJanela = "IDEMPOTENCY_TTL_HOURS";
    private const double JanelaPadraoEmHoras = 24;

    // Prazo da reserva, maior que o tempo máximo de execução declarado para a função: uma
    // execução ainda viva não pode ter a reserva sobrescrita por outra entrega, senão as
    // duas despachariam. Fica próximo dele para que reserva órfã de execução interrompida
    // libere a chave em segundos, em vez de travá-la pela janela inteira.
    private static readonly TimeSpan s_prazoEmAndamento = TimeSpan.FromSeconds(60);

    public static ServiceProvider Construir()
    {
        var servicos = new ServiceCollection();

        // A biblioteca de utilidades entra como provedor da interface de log padrão, e não
        // como substituta dela: o corpo dos handlers herdados continua registrando pela
        // mesma interface, e a saída sai estruturada.
        servicos.AddLogging(log => log.AddPowertoolsLogger());

        servicos.AddSingleton<EnviarBoasVindasHandler>();
        servicos.AddSingleton<EnviarConfirmacaoHandler>();
        servicos.AddSingleton<EnviarRecusaHandler>();
        servicos.AddSingleton<MessageDispatcher>();

        servicos.AddSingleton<IIdempotencyStore>(_ => new PowertoolsIdempotencyStore(
            ConstruirArmazenamento(),
            JanelaDeDeduplicacao(),
            s_prazoEmAndamento
        ));

        return servicos.BuildServiceProvider();
    }

    // O construtor auxiliar é a única via de construção do armazenamento. Os nomes de
    // atributo padrão da biblioteca já coincidem com os declarados na tabela, então bastam
    // nome da tabela e cliente.
    private static IPersistenceStore ConstruirArmazenamento() =>
        new DynamoDBPersistenceStoreBuilder()
            .WithTableName(NomeDaTabela())
            .WithDynamoDBClient(new AmazonDynamoDBClient())
            .Build();

    // Sem o nome da tabela não há onde deduplicar, e seguir sem deduplicação seria pior
    // que falhar na composição.
    private static string NomeDaTabela() =>
        Environment.GetEnvironmentVariable(VariavelTabela)
        ?? throw new InvalidOperationException(
            $"Variável de ambiente {VariavelTabela} ausente; sem ela não há tabela de deduplicação."
        );

    // A janela cai para o padrão quando a variável está ausente ou ilegível: uma janela
    // conhecida é preferível a interromper a composição por um valor acessório.
    private static TimeSpan JanelaDeDeduplicacao()
    {
        string? bruto = Environment.GetEnvironmentVariable(VariavelJanela);

        return double.TryParse(bruto, CultureInfo.InvariantCulture, out double horas) && horas > 0
            ? TimeSpan.FromHours(horas)
            : TimeSpan.FromHours(JanelaPadraoEmHoras);
    }
}

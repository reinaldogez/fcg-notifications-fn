using System.Diagnostics;
using FluentAssertions;

namespace Fcg.Notifications.Fn.Tests;

// O runtime ativa a função pelo construtor sem argumentos. Este teste cobra esse contrato
// localmente, antes que a primeira invocação na nuvem o cobre.
public class AtivacaoTests
{
    [Fact]
    public void DeveAtivarFuncaoSemArgumentosSemAlcancarRede()
    {
        using var ambiente = new AmbienteDeAtivacao();

        var relogio = Stopwatch.StartNew();
        var funcao = new Function();
        relogio.Stop();

        funcao.Should().NotBeNull();

        // Credencial e região vêm do ambiente e a sondagem do serviço de metadados está
        // desligada, então a composição resolve tudo em memória. Uma regressão que voltasse
        // a alcançar a rede aqui gastaria segundos em espera; o limite é o que a acusa.
        relogio.Elapsed.Should().BeLessThan(TimeSpan.FromSeconds(5));
    }
}

// Define as variáveis que a composição lê e restaura os valores anteriores ao final, para
// que o teste não deixe o processo alterado para os demais.
internal sealed class AmbienteDeAtivacao : IDisposable
{
    private static readonly string[] s_variaveis =
    [
        "IDEMPOTENCY_TABLE_NAME",
        "IDEMPOTENCY_TTL_HOURS",
        "AWS_REGION",
        "AWS_ACCESS_KEY_ID",
        "AWS_SECRET_ACCESS_KEY",
        "AWS_EC2_METADATA_DISABLED",
    ];

    private readonly Dictionary<string, string?> _anteriores = [];

    public AmbienteDeAtivacao()
    {
        foreach (string nome in s_variaveis)
        {
            _anteriores[nome] = Environment.GetEnvironmentVariable(nome);
        }

        Environment.SetEnvironmentVariable("IDEMPOTENCY_TABLE_NAME", "idempotencia-ativacao");
        Environment.SetEnvironmentVariable("IDEMPOTENCY_TTL_HOURS", "24");
        Environment.SetEnvironmentVariable("AWS_REGION", "us-east-1");
        Environment.SetEnvironmentVariable("AWS_ACCESS_KEY_ID", "ativacao");
        Environment.SetEnvironmentVariable("AWS_SECRET_ACCESS_KEY", "ativacao");
        Environment.SetEnvironmentVariable("AWS_EC2_METADATA_DISABLED", "true");
    }

    public void Dispose()
    {
        foreach (KeyValuePair<string, string?> anterior in _anteriores)
        {
            Environment.SetEnvironmentVariable(anterior.Key, anterior.Value);
        }
    }
}

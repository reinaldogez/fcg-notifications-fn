using Fcg.Notifications.Fn.Abstractions;
using FluentAssertions;

namespace Fcg.Notifications.Fn.Tests.Idempotencia;

// Asserções que valem para qualquer implementação da fronteira de deduplicação. Cada
// derivação fornece o armazenamento, e cada caso gera as próprias chaves, para que uma
// instância compartilhada entre casos não faça um interferir no resultado do outro.
public abstract class ContratoDeIdempotencia
{
    protected abstract IIdempotencyStore Store { get; }

    [Fact]
    public async Task PrimeiraMarcacaoDaChaveDeveDevolverVerdadeiro()
    {
        string chave = NovaChave();

        bool marcou = await Store.TryMarkAsync(chave, CancellationToken.None);

        marcou.Should().BeTrue();
    }

    [Fact]
    public async Task SegundaMarcacaoDaMesmaChaveDeveDevolverFalso()
    {
        string chave = NovaChave();

        bool primeira = await Store.TryMarkAsync(chave, CancellationToken.None);
        bool repetida = await Store.TryMarkAsync(chave, CancellationToken.None);

        primeira.Should().BeTrue();
        repetida.Should().BeFalse();
    }

    [Fact]
    public async Task ChavesDistintasNaoDevemInterferirEntreSi()
    {
        string primeiraChave = NovaChave();
        string segundaChave = NovaChave();

        bool marcouPrimeira = await Store.TryMarkAsync(primeiraChave, CancellationToken.None);
        bool marcouSegunda = await Store.TryMarkAsync(segundaChave, CancellationToken.None);

        marcouPrimeira.Should().BeTrue();
        marcouSegunda.Should().BeTrue();
    }

    private static string NovaChave() => Guid.NewGuid().ToString();
}

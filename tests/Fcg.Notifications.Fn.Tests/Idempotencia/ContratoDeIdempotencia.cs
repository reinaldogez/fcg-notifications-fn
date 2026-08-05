using AWS.Lambda.Powertools.Idempotency.Exceptions;
using Fcg.Notifications.Fn.Abstractions;
using FluentAssertions;

namespace Fcg.Notifications.Fn.Tests.Idempotencia;

// Asserções que valem para qualquer implementação da fronteira de deduplicação. Cada
// derivação fornece o armazenamento, e cada caso gera as próprias chaves, para que uma
// instância compartilhada entre casos não faça um interferir no resultado do outro.
public abstract class ContratoDeIdempotencia
{
    protected abstract IIdempotencyStore Store { get; }

    // Leva a reserva além do próprio prazo sem promovê-la, para exercitar o vencimento.
    // Cada derivação escolhe como: adiantando o relógio ou esperando de fato.
    protected abstract Task VencerReservaAsync();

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
        await Store.MarcarConclusaoAsync(chave, CancellationToken.None);
        bool repetida = await Store.TryMarkAsync(chave, CancellationToken.None);

        primeira.Should().BeTrue();
        repetida.Should().BeFalse();
    }

    // O caminho que a separação em duas fases existe para abrir: processamento que começou
    // e não terminou não pode bloquear a chave, senão a reentrega da mensagem é descartada
    // sem que o efeito de negócio tenha acontecido.
    [Fact]
    public async Task ChaveReservadaENaoPromovidaDeveSerMarcavelDeNovoAposOVencimento()
    {
        string chave = NovaChave();

        bool primeira = await Store.TryMarkAsync(chave, CancellationToken.None);
        await VencerReservaAsync();
        bool aposVencimento = await Store.TryMarkAsync(chave, CancellationToken.None);

        primeira.Should().BeTrue();
        aposVencimento.Should().BeTrue();
    }

    // O contrapeso do caso anterior: a promoção precisa durar além do prazo da reserva,
    // senão a deduplicação de mensagem efetivamente processada seria afrouxada.
    [Fact]
    public async Task ChavePromovidaNaoDeveSerMarcavelDeNovoAposOVencimentoDaReserva()
    {
        string chave = NovaChave();

        bool primeira = await Store.TryMarkAsync(chave, CancellationToken.None);
        await Store.MarcarConclusaoAsync(chave, CancellationToken.None);
        await VencerReservaAsync();
        bool aposVencimento = await Store.TryMarkAsync(chave, CancellationToken.None);

        primeira.Should().BeTrue();
        aposVencimento.Should().BeFalse();
    }

    // O caso concorrente: a segunda entrega chega enquanto a primeira ainda detém a
    // reserva, não vencida e não promovida. Precisa lançar, não devolver falso — devolver
    // falso classificaria a mensagem como já concluída, e ela nunca foi despachada.
    [Fact]
    public async Task SegundaMarcacaoComReservaAindaVivaDeveLancar()
    {
        string chave = NovaChave();

        bool primeira = await Store.TryMarkAsync(chave, CancellationToken.None);
        Func<Task> segunda = () => Store.TryMarkAsync(chave, CancellationToken.None);

        primeira.Should().BeTrue();
        await segunda.Should().ThrowAsync<IdempotencyItemAlreadyExistsException>();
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

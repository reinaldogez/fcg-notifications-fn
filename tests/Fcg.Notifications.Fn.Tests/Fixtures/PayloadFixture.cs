using System.Text.Json;

namespace Fcg.Notifications.Fn.Tests;

// Lê a amostra do gatilho copiada para o diretório de saída, para que a decodificação
// seja exercitada contra o payload de fio e não contra um documento escrito à mão.
internal static class PayloadFixture
{
    public static string PrimeiraMensagemBase64()
    {
        using var documento = JsonDocument.Parse(File.ReadAllText(Caminho()));

        JsonElement porFila = documento.RootElement.GetProperty("rmqMessagesByQueue");
        JsonElement primeiraFila = porFila.EnumerateObject().First().Value;
        JsonElement primeiraMensagem = primeiraFila.EnumerateArray().First();

        return primeiraMensagem.GetProperty("data").GetString()
            ?? throw new InvalidOperationException("Campo de dado vazio na amostra.");
    }

    private static string Caminho() => Path.Combine("Fixtures", "payload-esm-real.json");
}

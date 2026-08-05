using System.Text.Json;
using FluentAssertions;
using MassTransit.Serialization;

namespace Fcg.Notifications.Fn.Tests;

public class EnvelopeParserTests
{
    [Fact]
    public void DeveDecodificarEnvelopeDoPayloadReal()
    {
        string base64 = PayloadFixture.PrimeiraMensagemBase64();

        MessageEnvelope envelope = EnvelopeParser.Parse(base64);

        envelope.MessageId.Should().NotBeNullOrWhiteSpace();
        envelope.MessageType.Should().NotBeNullOrEmpty();
        envelope.Message.Should().NotBeNull();
    }

    [Fact]
    public void DeveExporCorpoComoElementoJson()
    {
        string base64 = PayloadFixture.PrimeiraMensagemBase64();

        MessageEnvelope envelope = EnvelopeParser.Parse(base64);

        envelope.Message.Should().BeOfType<JsonElement>();
    }

    [Fact]
    public void DeveRejeitarConteudoInvalido()
    {
        // A decodificação ignora espaço em branco, então o conteúdo precisa trazer
        // caractere fora do alfabeto de base64 para ser recusado na porta de entrada.
        Action acao = () => EnvelopeParser.Parse("conteudo invalido!");

        acao.Should().Throw<FormatException>();
    }
}

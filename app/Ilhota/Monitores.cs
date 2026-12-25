// Decide o que fazer quando o Windows avisa que os monitores mudaram.
// Jogo entrando em tela cheia dispara esse aviso dezenas de vezes, quase sempre sem mudar nada de verdade
// (um jogo chegou a mandar uns 40 avisos em 1 minuto, e a ilha era recriada em cada um).
namespace Ilhota;

static class Monitores
{
    public enum Acao { Nada, Esperar, Recriar }

    // "agora" e "criadas" descrevem os monitores (nome, lugar, tamanho, escala, principal) de hoje e de quando as ilhas nasceram
    public static Acao Decidir(string agora, string criadas, bool telaCheia) =>
        agora == criadas ? Acao.Nada : telaCheia ? Acao.Esperar : Acao.Recriar;
}

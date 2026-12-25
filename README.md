# Ilhota

A ilha no topo da tela que substitui a barra de tarefas do Windows. Preta, com dois olhinhos e a cor que você escolher.

## Instalar

1. Abra a página **Releases** deste projeto e baixe o **Ilhota-Instalador.exe** mais novo.
2. Dê dois cliques. Na primeira vez o Windows pode mostrar "O Windows protegeu o computador": clique em **Mais informações → Executar assim mesmo**.
3. Pronto: a Ilhota abre e passa a abrir sozinha quando o PC liga.

Não pede administrador. As atualizações instalam sozinhas.

## Se a barra do Windows sumir e não voltar

- **Ctrl + Alt + Shift + B** (funciona mesmo se a Ilhota travar), ou
- Menu Iniciar → **Devolver a barra do Windows**, ou
- Ctrl + Shift + Esc → Gerenciador de Tarefas → "Windows Explorer" → Reiniciar.

## Desinstalar

Configurações → Aplicativos → **Ilhota** → Desinstalar. A barra do Windows volta antes de qualquer coisa ser apagada.

## Onde ficam as coisas

| Pasta | O que tem |
| --- | --- |
| `%LOCALAPPDATA%\Programs\Ilhota` | O programa |
| `%APPDATA%\Ilhota` | Suas escolhas (`config.json`) e o registro de erros (`log.txt`) |
| `%LOCALAPPDATA%\Ilhota` | Navegador interno e atualização baixada |

## Para quem for mexer no código

Leia `docs/NOTAS-TECNICAS.md` antes. O ramo `trabalho` monta e testa sem publicar; as versões saem do `main`.

# Interface

## Janela de vidro no Windows 10

| Opção | Resultado | Uso |
|---|---|---|
| `ACCENT_ENABLE_BLURBEHIND` + tinta e ruído desenhados pelo WPF, sem `AllowsTransparency` | Fluida, por GPU, desfoque real do que está atrás | **Padrão ("Desfoque")** |
| `ACCENT_ENABLE_ACRYLICBLURBEHIND` | Mais rico, mas no Windows 10 1903+ o arrasto fica lento (comportamento conhecido do DWM) | Opção "Acrílico" |
| `AllowsTransparency=True` | Renderização por software, arrasto pior | Não usado |
| Fundo sólido | Quando escolhido ou quando a transparência do sistema está desligada | Opção "Sólido" + automático |

Um ruído gerado em código (128×128) e um brilho radial na cor de destaque dão a sensação de acrílico sem o custo do acrílico real.

## Janela e barra de título

- Cantos da própria janela: região arredondada (raio 8 px × escala) + borda de 1 px desenhada pelo WPF, que disfarça o serrilhado. Maximizada fica sem recorte.
- `WindowChrome` (`CaptionHeight` 44) mantém arrasto, duplo clique e Aero Snap do sistema.

## Ícones e tipografia

- Segoe MDL2 Assets (já vem no Windows 10) e ícones próprios em grade 24×24 no estilo Fluent.
- Segoe UI: títulos 28, subtítulos 15–16, corpo 13–14, legenda 12.

## Pré-visualização

`PreviewDesktop` é desenho WPF puro (papel de parede, janelas, barra e cursor) e nunca toca no sistema. Ela tem cerca de 1/3 do tamanho da tela, então raios e margens são ampliados para continuarem legíveis, e segue as mesmas regras do sistema (por exemplo, a barra flutuante encostada embaixo e o estilo dividido).

## Rascunho × sistema

Tudo o que se mexe vai para um **rascunho**. A barra "Alterações não aplicadas" aparece, e só **Aplicar** (ou aplicar um perfil) envia ao sistema. **Descartar** volta ao estado aplicado; **Reverter tudo** fica sempre visível (`Ctrl+Shift+R`).

## Idiomas

Todos os textos ficam em `src/Layerfold.App/Recursos/Textos.pt-BR.xaml`. Para traduzir, copie o arquivo como `Textos.<idioma>.xaml`; o app só oferece os idiomas cujo arquivo existe.

## Acessibilidade e DPI

- Navegação por teclado com foco visível; atalhos `Ctrl+1…6` (páginas), `Ctrl+Enter` (aplicar), `Ctrl+Shift+R` (reverter).
- `AutomationProperties.Name` em todos os controles.
- Manifesto `PerMonitorV2`; capturas em 125% e 150% em `docs/capturas`.

## Desempenho

| Situação | CPU | Memória (working set) |
|---|---|---|
| Na bandeja | ~0% | ~11 MB (+ ~26 MB do vigia) |
| Janela aberta, parada | 0–1% | ~140 MB |

Ao ir para a bandeja, a janela é destruída (e recriada ao abrir), liberando a árvore visual.

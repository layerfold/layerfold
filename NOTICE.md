# Créditos e licenças de terceiros

O Layerfold é distribuído sob a licença MIT (veja `LICENSE`). É um projeto independente, sem relação com a Microsoft nem com o Windhawk.

**Nenhum código GPL foi copiado.** Os projetos GPL abaixo serviram de estudo: entendemos *qual* técnica eles usam e escrevemos a nossa implementação do zero. Onde reaproveitamos ideias de projetos MIT, isso está indicado.

## Inspirações e estudo

| Projeto | Licença | O que aprendemos com ele |
|---|---|---|
| [RoundedTB](https://github.com/torchgm/RoundedTB) | GPL-3.0 | Barra com margens e cantos por região (`SetWindowRgn`) e o "split mode" (barra dividida). Base da ideia da barra flutuante e do estilo dividido. |
| [TranslucentTB](https://github.com/TranslucentTB/TranslucentTB) | GPL-3.0 | Transparência, desfoque e acrílico na barra via `SetWindowCompositionAttribute`, e como devolver o visual padrão (`WM_DWMCOMPOSITIONCHANGED`). |
| [TaskbarX](https://github.com/ChrisAnd1998/TaskbarX) | MIT | Centralizar os ícones movendo a lista de tarefas (`MSTaskListWClass`) sem injeção. |
| [Windhawk](https://github.com/ramensoftware/windhawk) | GPL-3.0 | Ideia de personalização em módulos independentes. |
| [ExplorerPatcher](https://github.com/valinet/ExplorerPatcher) | GPL-2.0 | Estudo da estrutura da barra e do Explorer. |
| [Open-Shell](https://github.com/Open-Shell/Open-Shell-Menu) | MIT | Referência de integração com o shell do Windows 10. |
| [FluentWpfCore](https://github.com/TwilightLemon/FluentWpfCore) | MIT | Efeitos de vidro (acrílico/desfoque) em janelas WPF no Windows 10. |
| [EarTrumpet](https://github.com/File-New-Project/EarTrumpet) | MIT | Referência de app de bandeja moderno em WPF. |
| [Lively Wallpaper](https://github.com/rocksdanister/lively) | GPL-3.0 | Inspiração para ideias futuras (papel de parede animado). |
| [Fluent UI System Icons](https://github.com/microsoft/fluentui-system-icons) | MIT | Estilo dos ícones da interface (desenhados por nós no mesmo estilo). |

## Dependências

| Pacote | Licença |
|---|---|
| [.NET](https://github.com/dotnet/runtime) e [WPF](https://github.com/dotnet/wpf) | MIT |
| [CommunityToolkit.Mvvm](https://github.com/CommunityToolkit/dotnet) | MIT |
| [xUnit](https://github.com/xunit/xunit) (só testes) | Apache-2.0 |

## Recursos do sistema

- Ícones da interface: fonte **Segoe MDL2 Assets**, que já vem no Windows 10 (não é redistribuída).
- Temas de cursor do Layerfold (Neon, Oceano, Grafite, Pôr do sol): desenhados pelo próprio app, em código.
- Temas de cursor importados pelo usuário pertencem aos seus autores; o Layerfold só copia os arquivos `.cur`/`.ani` para a pasta do usuário. O botão "Procurar temas na web" abre a biblioteca pública do [RW Designer](https://www.rw-designer.com/cursor-library), sem vínculo com o Layerfold.
- Trilha de fundo do vídeo de apresentação: composta e sintetizada em código para este projeto (tools/Video/Musica.cs), sem samples de terceiros. Livre para qualquer uso (CC0).

## Papéis de parede da biblioteca online

O Layerfold **não inclui** essas imagens e vídeos: a página Papéis de parede só busca e baixa, quando a pessoa clica, a partir de fontes livres, mostrando autor e licença de cada item e um link para a página original.

- **[Wikimedia Commons](https://commons.wikimedia.org/)** — fotos das categorias *Featured pictures* (licenças livres, como CC BY e CC BY-SA). Ao reutilizar uma foto, siga a licença indicada na página dela.
- **[NASA Image and Video Library](https://images.nasa.gov/)** — fotos e vídeos da NASA, em geral de domínio público ([diretrizes de uso](https://www.nasa.gov/nasa-brand-center/images-and-media/)). A NASA não endossa o Layerfold.

A técnica de mostrar uma janela atrás dos ícones da área de trabalho é conhecida e usada por apps como o [Lively Wallpaper](https://github.com/rocksdanister/lively) (GPL-3.0); a implementação do Layerfold foi escrita do zero.

## Dados do clima

O widget de clima usa a API gratuita do **[Open-Meteo](https://open-meteo.com/)** (dados sob [CC BY 4.0](https://creativecommons.org/licenses/by/4.0/)), sem conta e sem chave; o crédito aparece no próprio widget. Só o nome da cidade digitada é enviado.

## Pacotes de cursores incluídos

O Layerfold traz, embutidos no executável, pacotes de cursores de outros autores cujas licenças permitem redistribuição. Cada pacote vai com o `readme.txt` original do autor.

| Pacote | Autor | Licença | Origem |
|---|---|---|---|
| MechtaFork Clear Light | MechtaFork | [CC BY 4.0](https://creativecommons.org/licenses/by/4.0/) | [rw-designer.com](https://www.rw-designer.com/cursor-set/mechtafork-clear-light) |
| MechtaFork Clear Light Plain | MechtaFork | [CC BY 4.0](https://creativecommons.org/licenses/by/4.0/) | [rw-designer.com](https://www.rw-designer.com/cursor-set/mechtafork-clear-light-plain) |
| MechtaFork Gradient Light | MechtaFork | [CC BY 4.0](https://creativecommons.org/licenses/by/4.0/) | [rw-designer.com](https://www.rw-designer.com/cursor-set/mechtafork-gradient-light) |
| Star | The Sword of the Heart | CC BY | [rw-designer.com](http://www.rw-designer.com/cursor-set/star) |
| Dove | The Sword of the Heart | CC BY | [rw-designer.com](http://www.rw-designer.com/cursor-set/dove) |
| Red Transparent | †_ujeumer_† | Domínio público | [rw-designer.com](http://www.rw-designer.com/cursor-set/red-transparent-1) |
| Accessibility (para canhotos) | Mr. Zidgel | CC BY | [rw-designer.com](http://www.rw-designer.com/cursor-set/accessability-lh) |

Os arquivos não foram alterados; o Layerfold só os copia para `%APPDATA%\Layerfold\cursores\pacotes` e aponta o esquema de cursores do usuário para eles. Pacotes com licença "só uso pessoal", "não comercial" ou com arte de marcas de terceiros não são incluídos — esses podem ser usados por cada pessoa com o botão **Importar tema…**.

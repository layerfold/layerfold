# Guia do Layerfold

Tudo o que o painel faz, tela por tela. Se é a sua primeira vez, leia **[Primeiros passos](#primeiros-passos)** e depois só o que te interessar.

- [Primeiros passos](#primeiros-passos)
- [Como o painel pensa: rascunho × sistema](#como-o-painel-pensa-rascunho--sistema)
- [Início](#início)
- [Temas](#temas)
- [Papéis de parede](#papéis-de-parede)
- [Widgets](#widgets)
- [Módulos](#módulos)
  - [Papel de parede, ícones e sons](#papel-de-parede-ícones-e-sons) · [Cantos das janelas](#cantos-das-janelas) · [Barra flutuante](#barra-flutuante) · [Barra transparente](#barra-transparente) · [Ícones centralizados](#ícones-centralizados) · [Itens da barra](#itens-da-barra) · [Tema de cursor](#tema-de-cursor) · [Cores do sistema](#cores-do-sistema)
- [Perfis](#perfis)
- [Apps](#apps)
- [Configurações](#configurações)
- [Bandeja e atalhos](#bandeja-e-atalhos)
- [Se algo der errado](#se-algo-der-errado)

---

## Primeiros passos

1. Baixe o `Layerfold.exe` na página de **Releases** e coloque numa pasta fixa (ex.: `Documentos\Layerfold`). Se você ligar "Iniciar com o Windows", é desse lugar que ele vai abrir.
2. Abra. Na primeira vez o Windows pode mostrar **"O Windows protegeu o computador"**: clique em **Mais informações › Executar assim mesmo**.
3. Em **Início**, clique em **Estilo moderno**. A pré-visualização muda e aparece a barra **Alterações não aplicadas**.
4. Clique em **Aplicar** (ou `Ctrl+Enter`). Agora sim o Windows muda.
5. Quer desfazer? **Reverter tudo** na barra lateral, ou `Ctrl+Shift+R`.

---

## Como o painel pensa: rascunho × sistema

O painel tem duas "camadas":

| | Onde aparece | Quando muda |
|---|---|---|
| **Rascunho** | Na pré-visualização e nos controles | Na hora, a cada clique |
| **Sistema** | No seu Windows de verdade | Só ao clicar em **Aplicar** |

Enquanto o rascunho for diferente do sistema, a barra **Alterações não aplicadas** mostra quantas mudanças estão pendentes, e cada módulo mexido ganha a etiqueta **Pendente**.

- **Aplicar** — envia o rascunho para o Windows.
- **Descartar** — joga fora o rascunho e volta ao que está aplicado.
- **Reverter tudo** — desliga todos os módulos e devolve o visual original do Windows.

> A pré-visualização é uma **simulação**: ela nunca mexe no sistema.

---

## Início

<img src="capturas/1-inicio-escuro.png" width="760" alt="Início">

- **Pré-visualização:** uma área de trabalho em miniatura com janelas, barra e cursor, que segue tudo o que você liga.
- **Estado atual:** cada módulo com o status *Ligado*, *Desligado*, *Pendente* ou *Indisponível* (quando não se aplica ao seu Windows).
- **Sistema:** versão e build do Windows e se ele é totalmente compatível.
- **Perfis em destaque:** clique para pré-visualizar; aplique pela barra de pendências.

---

## Temas

<img src="capturas/2-temas-escuro.png" width="760" alt="Temas">

Um tema muda o Windows inteiro de uma vez: **papel de parede**, **ícones da área de trabalho**, **sons do sistema**, **cursor**, **cores** (modo escuro/claro e cor de destaque) e o visual das **janelas e da barra**. Tudo foi desenhado e composto em código para o Layerfold.

| Tema | Estilo | Clima |
|---|---|---|
| Aurora | Escuro | Aurora boreal, ícones turquesa e violeta, sons cristalinos |
| Cyber | Escuro | Pôr do sol retrô e grade neon, cursor neon, sintetizador |
| Sakura | Claro | Cerejeiras em rosa, sons de sino |
| Floresta | Escuro | Montanhas ao luar, ícones esmeralda, sons de madeira |
| Duna | Claro | Deserto ao entardecer, sons suaves |
| Grafite | Escuro | Minimalista com detalhes em azul, cliques discretos |

- **👁** mostra o tema na pré-visualização (nada muda no sistema).
- **Aplicar tema** aplica tudo. *Reverter tudo* devolve o papel de parede, os ícones, os sons e as cores originais.
- Quer só uma parte? Em **Módulos**, ligue só *Papel de parede*, *Ícones da área de trabalho* ou *Sons do sistema* e escolha o tema de cada um.
- No Windows 11, a parte de janelas e barra que não se aplica fica desligada sozinha; o resto funciona igual.

---

## Papéis de parede

<img src="capturas/3-papeis-escuro.png" width="760" alt="Papéis de parede">

| Aba | O que tem |
|---|---|
| **▶ Animados** | 21 animações: os seis **temas em movimento** e **15 cenas** (chuva, neve, oceano, estrelas cadentes, galáxia, bokeh, lava, chuva digital, brasas, fundo do mar, nuvens, ondas neon, fogos, gradiente fluido, pulso geométrico). **Animar** liga na hora; **Parar animação** volta ao papel de parede comum. |
| **🖼 Fotos 4K** | Gêneros: Paisagens, Espaço, Animais, Arquitetura, Plantas e flores, NASA · galáxias. Fotos em destaque da Wikimedia Commons (licenças livres) e da NASA (domínio público), só com 4K ou mais. **Usar** baixa a versão 4K e aplica; o ícone ↗ abre a página original com a licença. |
| **🚀 Vídeos do espaço** | Vídeos da NASA: **Usar** baixa e põe como papel de parede animado. |
| **📁 Meus arquivos** | O que você baixou ou importou (**Importar GIF, vídeo ou imagem…**), com crédito; **Usar** ou excluir. |

### Ajustes de exibição

O cartão **Ajustes de exibição**, no topo da página, vale para o que estiver aplicado (a animação, se houver; senão o papel de parede comum). Tudo muda **ao vivo**, sem apertar Aplicar:

| Ajuste | O que faz |
|---|---|
| **Em qual tela** | Todas as telas, só a principal ou um monitor específico (aparece com 2 monitores ou mais). |
| **Proporção** | Preencher (corta as sobras), Ajustar (mostra tudo, com bordas), Esticar ou Centralizar. |
| **Velocidade** | De 25% a 300%, para animações, GIFs e vídeos. |
| **Brilho, contraste, saturação, matiz** | Nas animações, aplicados pela placa de vídeo; nas fotos, o Layerfold gera uma cópia ajustada. **Padrão** volta tudo ao normal. |

Os mesmos ajustes aparecem nas opções dos módulos *Papel de parede* e *Papel de parede animado* e no **painel rápido da bandeja**.

Como funciona:

- A animação roda numa janela do Layerfold **atrás dos ícones** da área de trabalho (no Windows 10 e no 11), uma por monitor, com o papel de parede comum por baixo.
- Ela **pausa sozinha** quando uma janela maximizada ou em tela cheia cobre aquele monitor (jogos, vídeos) e, se quiser, na bateria — opções no módulo *Papel de parede animado*.
- Gasto típico: 1–2% da CPU com os temas animados; vídeos usam a placa de vídeo.
- Tudo baixado fica em `%APPDATA%\Layerfold\papeis` e sai com *Remover do PC*.

---

## Widgets

<img src="capturas/4-widgets-escuro.png" width="760" alt="Widgets">

Cada cartão mostra o widget **ao vivo** e tem uma chave para pôr na área de trabalho. Tudo vale na hora, sem *Aplicar*.

| Widget | O que mostra |
|---|---|
| **Relógio** | Hora grande e a data; segundos e formato 24 h nas opções. |
| **Calendário** | O mês inteiro, com hoje marcado na cor de destaque. |
| **Clima** | Agora e os próximos 3 dias. Digite a cidade em *Cidade do clima* (Enter para confirmar); °C ou °F. Dados do [Open-Meteo](https://open-meteo.com/), atualizados a cada 20 minutos — só o nome da cidade sai do PC. |
| **Desempenho** | Processador (com gráfico do último minuto), memória, espaço livre no disco do sistema e velocidade da rede. |
| **Tocando agora** | O que toca no Spotify, no navegador e em outros players (os mesmos que aparecem no controle de volume do Windows), com capa e botões anterior · tocar/pausar · próxima. |
| **Notas** | Um bloco de anotações; o texto é guardado sozinho em `%APPDATA%\Layerfold\widget-notas.txt`. |

**Aparência e comportamento:** estilo (vidro, escuro, claro ou cor de destaque), opacidade, tamanho (75% a 150%) e onde ficam:

- **Na área de trabalho:** atrás das janelas, como parte do fundo. Quando você mostra a área de trabalho (`Win+D` ou clicando nela), eles aparecem por cima.
- **Sempre visíveis:** por cima de tudo.

Com **Travar posição** desligado, arraste qualquer widget com o mouse; a posição fica guardada. *Reorganizar posições* volta todos para uma coluna à direita da tela principal. O painel da bandeja tem uma chave para mostrar ou esconder os widgets de uma vez.

Os widgets são janelas do próprio Layerfold: não mudam nada no Windows, gastam menos de 1% da CPU juntos e somem com *Reverter tudo* ou ao sair.

---

## Módulos

<img src="capturas/5-modulos-escuro.png" width="760" alt="Módulos">

Cada cartão tem uma chave para ligar e, quando ligado, abre as opções. Embaixo de algumas opções aparece um aviso em cinza explicando limites do Windows. Use a busca no topo para achar um módulo pelo nome.

### Papel de parede, ícones e sons

Três módulos com a mesma opção: **Tema**.

| Módulo | O que muda |
|---|---|
| **Papel de parede** | Gera o papel de parede do tema na resolução da tela principal e aplica preenchendo a tela. |
| **Ícones da área de trabalho** | Este Computador, pasta do usuário, Rede e Lixeira (vazia e cheia). Para ver esses ícones, ligue-os em Configurações do Windows › Personalização › Temas › Configurações de ícones da área de trabalho. |
| **Sons do sistema** | Bipe, informação, aviso, erro, notificações, dispositivos conectados/desconectados e controle de conta. Ao aplicar, você ouve a notificação do tema. |

Os originais ficam guardados e voltam ao desligar o módulo, ao reverter ou ao sair.

### Cantos das janelas

Os cantos arredondados são um **recurso nativo do Windows 11**.

- **Windows 10:** o módulo fica bloqueado.
- **Windows 11:** ligue para **desativar** o arredondamento (cantos retos) ou escolher **Arredondamento menor**. Vale para as janelas abertas e as que abrirem depois. Desligue o módulo para voltar ao padrão do Windows 11. Alguns programas definem os próprios cantos e podem ignorar.

### Barra flutuante

Dá à barra de tarefas pontas arredondadas e laterais afastadas da borda.

| Opção | O que faz |
|---|---|
| **Estilo** | **Inteira** (uma barra só) ou **Dividida em pílulas**: Iniciar, apps e relógio em blocos separados, como no Windows 11. A pílula dos apps acompanha os ícones. |
| **Margem** | Quanto as laterais se afastam (0–24 px). |
| **Raio** | Curvatura das pontas. O Layerfold reduz sozinho se a curva for cortar o logotipo do Iniciar. |

Vale para a **tela principal**. A barra fica encostada embaixo de propósito: é ali que o Windows 10 desenha o traço sob os apps abertos.

> Dica: **Dividida** + **Ícones centralizados** é o visual mais parecido com o Windows 11.

### Barra transparente

| Opção | O que faz |
|---|---|
| **Em qual tela** | Todas, só a principal ou um monitor específico (aparece com 2+ monitores). |
| **Efeito** | **Transparente**, **Desfoque** ou **Acrílico**. |
| **Tinta** | Quanto de cor escura fica por cima (0–100%). |
| **Ficar opaca com janela maximizada** | A barra volta ao normal enquanto houver uma janela maximizada naquela tela. |

O Explorer às vezes devolve o visual padrão da barra; o Layerfold percebe e reaplica em menos de um segundo.

### Ícones centralizados

Move os ícones dos programas para o centro da barra, com animação suave quando um app abre ou fecha. Com 2+ monitores, dá para escolher em qual tela. No Windows 11 usa a opção nativa do sistema.

### Itens da barra

Liga e desliga partes da barra e do relógio. **Ao ligar o módulo, cada opção já vem com o estado atual do seu Windows** — nada muda até você mexer.

| Grupo | Opções |
|---|---|
| Relógio | Formato 24h/12h, mostrar segundos, mostrar o relógio |
| Ícones do sistema | Volume, rede, bateria (notebooks), todos os ícones da área de notificação |
| Notificações | Central de notificações, notificações aparecendo na tela |
| Botões | Pesquisa (caixa, ícone ou oculta), Visão de Tarefas, Pessoas, Reunir Agora, Notícias e interesses, ícones pequenos |

Algumas opções (relógio, segundos, volume, rede, bateria, central, Reunir Agora) só valem com a barra reiniciada: o Layerfold faz isso sozinho ao aplicar — a barra some por uns 2 segundos e **as pastas abertas no Explorer fecham**. Botões que não existem na sua versão do Windows simplesmente não fazem efeito.

### Tema de cursor

<img src="capturas/10-cursor-escuro.png" width="760" alt="Galeria e prévia dos cursores">

Com o módulo ligado aparecem a **galeria** (o ponteiro de cada tema; um clique escolhe) e a faixa **Ponteiros deste tema**, com os 8 ponteiros principais do tema escolhido. A pré-visualização ao vivo também usa o ponteiro de verdade.

| Opção | O que faz |
|---|---|
| **Tema** | Os 4 do Layerfold (Neon, Oceano, Grafite, Pôr do sol), os **7 pacotes incluídos** (MechtaFork Clear Light, Clear Light Plain, Gradient Light, Star, Dove, Red Transparent, Accessibility para canhotos — com o nome do autor) ou um tema importado (marcado com ⇣). A pré-visualização mostra o ponteiro de verdade de cada pacote. |
| **Tamanho** | 32, 48 ou 64 px. |

**Importar tema…** aceita o que você baixar da internet (o Layerfold descobre qual arquivo é cada cursor pelo `install.inf`, pelo esquema `.crs` do RW Designer ou pelos nomes):

- um **`.zip`** com o tema;
- o **`install.inf`** de um tema já extraído (o Layerfold lê qual arquivo é cada cursor);
- arquivos **`.cur`/`.ani`** soltos (ele adivinha pelo nome: *Normal*, *Busy*, *Text*, *Link*…).

Só arquivos de cursor válidos são copiados; nada é executado. **Procurar temas na web** abre uma biblioteca pública de cursores. **Remover tema importado** apaga o tema escolhido (se não estiver em uso).

### Cores do sistema

| Opção | O que faz |
|---|---|
| **Modo dos aplicativos** | Claro ou escuro para os apps. |
| **Modo do Windows** | Claro ou escuro para barra, Iniciar e central. |
| **Cor de destaque** | Manter a atual, automática (do papel de parede), a mesma do Layerfold, ou uma de 12 cores. |
| **Efeitos de transparência** | Liga/desliga a transparência do Windows. |
| **Destaque no Iniciar, barra e central** / **nas barras de título** | Pinta essas áreas com a cor de destaque. |

Como em Itens da barra, tudo começa com os valores atuais do seu Windows. O Iniciar pode só mudar de cor por completo depois de sair e entrar na conta.

---

## Perfis

<img src="capturas/6-perfis-escuro.png" width="760" alt="Perfis">

Um perfil é uma combinação de módulos e opções.

| Incluídos | |
|---|---|
| **Estilo moderno** | Cantos, barra flutuante em acrílico e ícones no centro |
| **Minimalista** | Barra transparente e ícones centralizados |
| **Neon noturno** | Cantos generosos, barra flutuante desfocada e cursor neon |
| **Original** | O Windows como veio |

Em cada cartão: **Aplicar**, **👁 Pré-visualizar**, **Duplicar** e **Exportar** (arquivo `.json`). No topo: **Importar** e **Criar a partir do atual** (salva o que está na pré-visualização). Clique no nome de um perfil seu para renomear.

---

## Apps

<img src="capturas/7-apps-escuro.png" width="760" alt="Apps">

Para quem acabou de formatar o PC: links **oficiais** de download, organizados por categoria.

- **✓ Instalado** aparece nos programas que o Layerfold encontrou no seu PC (inclusive apps da Microsoft Store).
- **Baixar / Abrir** leva ao site oficial. **Instalar com winget** (quando disponível) abre uma janela do instalador oficial da Microsoft para você acompanhar.
- **☆** marca favoritos; **Faltando instalar** mostra só o que você ainda não tem.
- **Verificar de novo** relê o que está instalado; **Limpar visitados** zera as marcas de "visitado".

---

## Configurações

<img src="capturas/8-configuracoes-escuro.png" width="760" alt="Configurações">

| Seção | Opções |
|---|---|
| **Aparência** | Tema escuro/claro do painel, cor de destaque (sugestões ou código hex) e fundo da janela: **Desfoque** (mais fluido), **Acrílico** (mais rico, pode deixar o arrasto lento no Windows 10) ou **Sólido**. |
| **Inicialização** | Iniciar com o Windows, iniciar minimizado na bandeja e **atalhos globais**. |
| **Backup e restauração** | Salva configurações, perfis e o estado aplicado num `.zip`; restaure em outro PC ou depois de formatar. |
| **Idioma** | Português ou inglês; troca na hora. |
| **Remover** | **Remover do PC**: restaura o visual, desliga o início automático e apaga os dados; depois é só apagar o `.exe`. |

---

## Bandeja e atalhos

Fechar a janela **não** fecha o Layerfold: ele fica na bandeja (perto do relógio), mantendo o visual.

- **Um clique** no ícone abre o **painel rápido**: a animação atual (anterior · pausar · próxima), uma chave para os widgets, os ajustes de tela, proporção, velocidade e cores, *Abrir o painel* e *Reverter tudo*. Clique fora ou `Esc` para fechar.
- **Dois cliques** abrem o painel completo.
- **Botão direito**: abrir o painel, ajustes rápidos, aplicar um perfil, *Reverter tudo* ou **Sair** (o visual original volta; na próxima abertura, o que estava aplicado volta sozinho).

<img src="capturas/11-bandeja-escuro.png" width="300" alt="Painel rápido da bandeja">

### Atualizações

Em **Configurações › Atualizações** (e em **Sobre**), *Verificar agora* consulta a página de lançamentos do projeto no GitHub. Com **Procurar atualizações sozinho** ligado, o Layerfold verifica ao abrir, no máximo uma vez por dia, e avisa pela bandeja e na barra lateral quando há versão nova, mostrando as novidades. Ele nunca baixa nem instala nada sozinho: *Ver e baixar* abre a página do lançamento.

| Atalho | Onde | O que faz |
|---|---|---|
| `Ctrl+Enter` | Painel | Aplicar |
| `Ctrl+Shift+R` | Painel | Reverter tudo |
| `Ctrl+1` … `Ctrl+9` | Painel | Ir para Início, Temas, Papéis de parede, Widgets, Módulos, Perfis, Apps, Configurações, Sobre |
| `Ctrl+Alt+Shift+R` | Qualquer lugar | Reverter tudo |
| `Ctrl+Alt+Shift+P` | Qualquer lugar | Aplicar o próximo perfil em destaque |

---

## Se algo der errado

O Layerfold é **beta**. Se algo ficar estranho:

1. **`Ctrl+Shift+R`** ou **Reverter tudo** — devolve o visual original.
2. Ainda estranho? **Saia** pelo ícone da bandeja.
3. Ainda? Reinicie o PC. O Layerfold nunca altera arquivos do sistema; nada é permanente.

Se o app fechou sozinho, na próxima abertura ele avisa e já terá restaurado tudo.

**Ajude a corrigir:** abra uma issue com a versão do Windows (`Win+R` › `winver`), os passos e, se puder, os arquivos de `%APPDATA%\Layerfold\logs` (confira antes se não há nada pessoal).

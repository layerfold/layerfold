# Guia do Layerfold

Tudo o que o painel faz, tela por tela. Se é a sua primeira vez, leia **[Primeiros passos](#primeiros-passos)** e depois só o que te interessar.

- [Primeiros passos](#primeiros-passos)
- [Como o painel pensa: rascunho × sistema](#como-o-painel-pensa-rascunho--sistema)
- [Início](#início)
- [Módulos](#módulos)
  - [Cantos arredondados](#cantos-arredondados) · [Barra flutuante](#barra-flutuante) · [Barra transparente](#barra-transparente) · [Ícones centralizados](#ícones-centralizados) · [Itens da barra](#itens-da-barra) · [Tema de cursor](#tema-de-cursor) · [Cores do sistema](#cores-do-sistema)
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

## Módulos

<img src="capturas/2-modulos-escuro.png" width="760" alt="Módulos">

Cada cartão tem uma chave para ligar e, quando ligado, abre as opções. Embaixo de algumas opções aparece um aviso em cinza explicando limites do Windows. Use a busca no topo para achar um módulo pelo nome.

### Cantos arredondados

Arredonda as janelas dos programas.

| Opção | O que faz |
|---|---|
| **Raio** | Tamanho da curva (2–16 px). 8 lembra o Windows 11. |
| **Acabamento** | **Suave** (padrão) com bordas lisas; **Nítido** é mais leve, com um leve serrilhado. |
| **Arredondar também janelas maximizadas** | Por padrão, janelas maximizadas ficam retas, como no Windows 11. |
| **Janelas com barra de título clássica** | **Não mexer** ou **Só cantos de baixo** — veja abaixo. |

**Por que algumas janelas só arredondam embaixo?** No Windows 10, quando o próprio sistema desenha a barra de título (Explorer, Configurações, Bloco de Notas, programas antigos), ele ignora o recorte nos cantos de cima. Programas que desenham a própria barra (Chrome, Edge, VS Code, Discord, Spotify, Office) arredondam nos quatro cantos. Detalhes técnicos em [tecnico/cantos-arredondados.md](tecnico/cantos-arredondados.md).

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

| Opção | O que faz |
|---|---|
| **Tema** | Neon, Oceano, Grafite, Pôr do sol, ou um tema importado (marcado com ⇣). |
| **Tamanho** | 32, 48 ou 64 px. |

**Importar tema…** aceita o que você baixar da internet:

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

<img src="capturas/3-perfis-escuro.png" width="760" alt="Perfis">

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

<img src="capturas/4-apps-escuro.png" width="760" alt="Apps">

Para quem acabou de formatar o PC: links **oficiais** de download, organizados por categoria.

- **✓ Instalado** aparece nos programas que o Layerfold encontrou no seu PC (inclusive apps da Microsoft Store).
- **Baixar / Abrir** leva ao site oficial. **Instalar com winget** (quando disponível) abre uma janela do instalador oficial da Microsoft para você acompanhar.
- **☆** marca favoritos; **Faltando instalar** mostra só o que você ainda não tem.
- **Verificar de novo** relê o que está instalado; **Limpar visitados** zera as marcas de "visitado".

---

## Configurações

<img src="capturas/5-configuracoes-escuro.png" width="760" alt="Configurações">

| Seção | Opções |
|---|---|
| **Aparência** | Tema escuro/claro do painel, cor de destaque (sugestões ou código hex) e fundo da janela: **Desfoque** (mais fluido), **Acrílico** (mais rico, pode deixar o arrasto lento no Windows 10) ou **Sólido**. |
| **Inicialização** | Iniciar com o Windows, iniciar minimizado na bandeja e **atalhos globais**. |
| **Backup e restauração** | Salva configurações, perfis e o estado aplicado num `.zip`; restaure em outro PC ou depois de formatar. |
| **Idioma** | Idioma do painel. |
| **Remover** | **Remover do PC**: restaura o visual, desliga o início automático e apaga os dados; depois é só apagar o `.exe`. |

---

## Bandeja e atalhos

Fechar a janela **não** fecha o Layerfold: ele fica na bandeja (perto do relógio), mantendo o visual. Pelo ícone da bandeja dá para abrir o painel, aplicar um perfil ou **Sair** (o visual original volta; na próxima abertura, o que estava aplicado volta sozinho).

| Atalho | Onde | O que faz |
|---|---|---|
| `Ctrl+Enter` | Painel | Aplicar |
| `Ctrl+Shift+R` | Painel | Reverter tudo |
| `Ctrl+1` … `Ctrl+6` | Painel | Ir para Início, Módulos, Perfis, Apps, Configurações, Sobre |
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

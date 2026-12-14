# Changelog

Todas as mudanças importantes do Layerfold ficam aqui. Formato baseado em [Keep a Changelog](https://keepachangelog.com/pt-BR/1.1.0/); versões seguem [SemVer](https://semver.org/lang/pt-BR/).

## [0.6.0] - 2026-12-14

### Novo
- **Widgets na área de trabalho** (página nova, `Ctrl+4`): relógio, calendário, clima (Open-Meteo, sem conta), desempenho (processador, memória, disco e rede), tocando agora (Spotify, navegador e outros, com capa e controles) e notas. Quatro estilos, opacidade e tamanho; arrastar para posicionar (a posição fica guardada) ou travar; na área de trabalho ou sempre visíveis. Prévias ao vivo na página e chave no painel da bandeja. Juntos, menos de 1% da CPU.
- Os atalhos de página agora vão de `Ctrl+1` a `Ctrl+9`.

### Mais rápido
- O painel abre cerca de 0,5 s mais rápido: as prévias dos perfis viraram imagens desenhadas uma vez, quando a interface está ociosa; o ícone da bandeja é criado logo depois de a janela aparecer; as miniaturas dos temas ficam guardadas em disco e são lidas em vez de redesenhadas.
- O `.exe` vem com o código já compilado (ReadyToRun): abertura e primeira visita a cada página mais rápidas (o arquivo fica maior).

### Estabilidade
- Um erro inesperado nas threads do papel de parede animado ou dos widgets é anotado em `logs\erros.log` e não fecha mais o app.

## [0.5.1] - 2026-12-11

### Corrigido
- O painel podia **travar** ao abrir Módulos (ou outra página com prévias) enquanto as miniaturas das cenas animadas ainda eram geradas pela primeira vez. As miniaturas agora são desenhadas sem relógios de animação, e os desenhos feitos a partir da interface não esperam mais por outra thread.
- Na biblioteca online, alguns autores da Wikimedia Commons trazem um parágrafo inteiro no campo de autor: o cartão ficava enorme e sobrava espaço vazio com a janela pequena. O crédito agora é encurtado e fica numa linha só.
- As grades de cartões (animações, fotos, vídeos e perfis) ajustam o número de colunas à largura da janela, e o cartão de ajustes vira uma coluna só quando a janela é estreita.

## [0.5.0] - 2026-12-11

### Novo
- **15 cenas animadas** além dos 6 temas em movimento (21 no total): chuva na cidade, neve nas montanhas, oceano, estrelas cadentes, galáxia, luzes bokeh, lâmpada de lava, chuva digital, brasas, fundo do mar, céu de nuvens, ondas neon, fogos de artifício, gradiente fluido e pulso geométrico. Todas desenhadas em código, quase sempre abaixo de 2% da CPU.
- **Ajustes de exibição ao vivo** para papéis de parede animados e comuns: em qual tela (todas, a principal ou uma específica), proporção (preencher, ajustar, esticar, centralizar), velocidade da animação (25% a 300%) e cores (brilho, contraste, saturação e matiz). Nas animações, as cores são aplicadas pela placa de vídeo, sem recriar nada.
- **Painel rápido na bandeja:** um clique no ícone abre a animação atual (anterior · pausar · próxima) e os ajustes; dois cliques abrem o painel completo.
- **Atualizações:** "Verificar agora" em Configurações e Sobre, e verificação automática (no máximo uma vez por dia, pode ser desligada) com aviso na bandeja e na barra lateral. Só avisa e abre a página de download.
- O papel de parede comum agora pode ir só para um monitor, com a imagem original de cada monitor guardada e devolvida.

### Corrigido
- Se o papel de parede original era o cache do próprio Windows (`TranscodedWallpaper`), desligar um papel de parede do Layerfold podia devolver a última imagem aplicada em vez da original. Agora a imagem original é copiada antes de mudar.
- Se o Explorer recria a camada da área de trabalho (reinício do Explorer ou troca de papel de parede), a animação se reanexa sozinha em vez de sumir.

## [0.4.0] - 2026-12-11

### Novo
- **Página Papéis de parede**, com quatro abas:
  - **Animados:** os seis temas em movimento (aurora, grade neon, pétalas, vagalumes, areia, partículas), atrás dos ícones da área de trabalho.
  - **Fotos 4K:** biblioteca por gênero (Paisagens, Espaço, Animais, Arquitetura, Plantas e flores, NASA) com fotos em destaque da Wikimedia Commons e da NASA, só 4K ou mais, com autor e licença.
  - **Vídeos do espaço:** vídeos da NASA como papel de parede animado.
  - **Meus arquivos:** importe GIF, MP4 ou imagem; o que foi baixado fica listado com crédito.
- Módulo **Papel de parede animado** (Windows 10 e 11): uma janela por monitor atrás dos ícones; pausa sozinho com janela maximizada ou em tela cheia e na bateria; o papel de parede comum fica por baixo. Restauração também após queda.
- O módulo **Papel de parede** aceita as fotos baixadas ou importadas.
- Atalhos de página: `Ctrl+1` a `Ctrl+8`.

## [0.3.1] - 2026-12-10

### Novo
- **Prévia dos cursores** no módulo Tema de cursor: galeria com o ponteiro de cada tema (os 4 do Layerfold, os 7 pacotes incluídos e os importados) — um clique escolhe — e a faixa com os 8 ponteiros principais do tema escolhido (normal, ajuda, em segundo plano, ocupado, texto, link, indisponível e mover).

## [0.3.0] - 2026-12-10

### Novo
- **7 pacotes de cursores incluídos** no app (licenças livres, com crédito no NOTICE.md): MechtaFork Clear Light, Clear Light Plain e Gradient Light, Star, Dove, Red Transparent e Accessibility (para canhotos). Aparecem junto dos temas do Layerfold no módulo Tema de cursor; **Procurar temas na web** e **Importar tema…** continuam lá.
- A pré-visualização mostra o ponteiro real dos pacotes e dos temas importados (lido do `.cur`/`.ani`).
- O importador de cursores entende o esquema `.crs` do RW Designer, tolera arquivos repetidos no `.zip` e escolhe um ponteiro principal quando o pacote não diz qual é.

### Corrigido
- **"Aplicar tema" não fazia nada**: os botões dos cartões de tema não alcançavam o comando. Agora o tema é aplicado na hora.

### Melhorado
- Os arquivos de todos os temas são preparados em segundo plano ao abrir a página Temas: o papel de parede muda em menos de 0,1 s depois do clique.
- Início: faixa **Experimente um tema** com os seis temas (um clique pré-visualiza) no lugar do espaço vazio; lista de estado mais compacta.
- Temas: o tema aplicado ganha contorno na cor dele e o botão vira "✓ Aplicado"; o tema em pré-visualização fica destacado.

## [0.2.0] - 2026-12-10

### Novo
- **Temas completos** (página Temas): Aurora, Cyber, Sakura, Floresta, Duna e Grafite. Um clique muda papel de parede, ícones da área de trabalho, sons do sistema, cursor, cores e modo escuro/claro, janelas e barra. Tudo desenhado e composto em código, sem arquivos de terceiros. Funciona no Windows 10 e no 11.
- Módulos **Papel de parede**, **Ícones da área de trabalho** e **Sons do sistema**, cada um com escolha de tema, com os originais guardados e restaurados (inclusive após queda).
- **Painel em inglês**: troque em Configurações › Idioma, na hora.
- Pré-visualização mostra o papel de parede e os ícones do tema.
- **Cantos das janelas:** no Windows 10 o módulo foi bloqueado (os cantos arredondados são nativos do Windows 11). No Windows 11 ele passa a desativar os cantos nativos (retos) ou deixá-los menores.
- Atalhos de página agora vão de `Ctrl+1` a `Ctrl+7` (nova página Temas).

## [0.1.0] - 2026-12-09

Primeira versão pública. Distribuída como **um único arquivo, `Layerfold.exe`** (portátil, com o .NET embutido, sem instalador e sem administrador).

### Módulos
- **Cantos arredondados** nas janelas, com suavização (acabamentos Suave e Nítido) e sem as "quinas" da borda do sistema; opção para janelas maximizadas e para janelas com barra de título clássica (só cantos de baixo).
- **Barra flutuante**: pontas arredondadas e laterais afastadas, estilo inteiro ou dividido em pílulas (Iniciar · apps · relógio). Na tela principal.
- **Barra transparente**: transparente, desfoque ou acrílico, com tinta ajustável e modo "opaca com janela maximizada"; escolha de tela em sistemas com vários monitores.
- **Ícones centralizados** com animação (no Windows 11 usa a opção nativa).
- **Itens da barra**: formato da hora, segundos no relógio, ícones de volume/rede/bateria, central e notificações, pesquisa, Visão de Tarefas, Pessoas, Reunir Agora, ícones pequenos, Notícias e interesses.
- **Tema de cursor**: Neon, Oceano, Grafite e Pôr do sol (32/48/64 px) e importação de temas baixados (`.zip`, `install.inf`, `.cur`, `.ani`).
- **Cores do sistema**: modo claro/escuro (apps e Windows), transparência, cor de destaque (paleta, automática ou a do Layerfold), destaque no Iniciar/barra e nas barras de título.

### Painel
- Pré-visualização ao vivo: nada muda até clicar em **Aplicar**; **Reverter tudo** (`Ctrl+Shift+R`) volta ao original.
- Perfis prontos (Estilo moderno, Minimalista, Neon noturno, Original) e perfis próprios com importar/exportar JSON.
- Página **Apps** com downloads oficiais para depois de formatar o PC, detecção do que já está instalado e instalação pelo winget.
- Atalhos globais (`Ctrl+Alt+Shift+R` e `Ctrl+Alt+Shift+P`), bandeja, início com o Windows, backup e restauração das configurações.
- Tema escuro e claro, cor de destaque, avisos claros sobre limitações de cada opção no Windows 10 e no 11.
- **Remover do PC** (`--desinstalar`): restaura tudo, desliga o início automático e apaga os dados.

### Segurança
- Sem injeção de código e sem administrador; só chaves do registro do usuário (HKCU).
- Cópia dos valores originais antes de qualquer mudança; restauração ao desligar, reverter, sair e após queda (processo vigia embutido no próprio `.exe`).

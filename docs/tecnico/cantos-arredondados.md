# Cantos arredondados no Windows 10

O Windows 10 não tem API para arredondar janelas de outros programas (o `DWMWA_WINDOW_CORNER_PREFERENCE` só existe no 11). O Layerfold faz isso **sem injetar código**, combinando duas técnicas.

## Como funciona

| | Nítido | Suave (padrão) |
|---|---|---|
| Recorte | Região (`SetWindowRgn`) sobre a área visível da janela; fica o pixel com ≥ 50% de cobertura do círculo. | A região tira todos os pixels parciais da curva. |
| Acabamento | Serrilhado leve ("escada"). | Quatro janelas *layered* por janela-alvo, transparentes ao clique, pintam os pixels parciais com alfa = cobertura, na cor do conteúdo (antialiasing real). |
| Borda do sistema | Coberta (veja abaixo). | Coberta. |

- A cobertura de cada pixel do canto é calculada com 6×6 sub-amostras (`Core/Geometria/MascaraCanto`).
- A janela é seguida por **ganchos WinEvent fora de processo** (`SetWinEventHook` sem DLL): foco, mudança de ordem, minimizar/restaurar, mostrar/esconder e, **por processo**, movimento e tamanho. Um gancho global de posição receberia cada movimento do ponteiro do mouse (milhares por segundo); filtrado por processo, recebe zero.
- Durante o arrasto, as camadas somem (`MOVESIZESTART`) e voltam ao soltar, para não ficarem um quadro atrasadas.

### Sem "quinas"

O DWM desenha a borda de 1 px da janela **fora** da região, deixando um contorno quadrado em volta da curva; em apps com barra de título própria aparece ainda uma linha branca de 1 px no topo. As janelas-camada cobrem esses pixels (só fora da curva) com a cor do que está atrás da janela, lida logo fora de cada canto e misturada à cor do conteúdo pela cobertura.

### Barra de título do sistema

Quando o **DWM desenha a barra de título** (Explorer, Bloco de Notas, apps clássicos e apps da Loja), a região recorta o clique mas **não a imagem** da barra: os cantos de cima continuam quadrados, os de baixo arredondam. Desligar a moldura do DWM (`DWMWA_NCRENDERING_POLICY`) recortaria tudo, mas troca a barra pelo visual "Windows 7 Básico", então essa saída foi descartada.

Por isso:

- janelas que **desenham a própria barra** (Chrome, Edge, VS Code, Discord, Spotify, Office, apps WPF/Electron) arredondam nos 4 cantos; a detecção é automática (`Janelas.TituloProprio`: a área de cliente começa no topo da moldura);
- `CabinetWClass` (Explorer) e `ApplicationFrameWindow` (apps da Loja) são tratadas como barra do sistema;
- para essas, a opção **"Janelas com barra de título clássica"** oferece *Não mexer* (padrão) ou *Só cantos de baixo*.

## Medições

Windows 10 21H2, escala 100%, três janelas de teste, raio 8 → 14.

| | Nítido | Suave |
|---|---|---|
| Ativar | 18 ms | 110 ms |
| CPU em repouso | 0 | 0 |
| 400 movimentos/redimensionamentos por programa (≈ 6 s) | ≈ 6% de um núcleo | ≈ 10% de um núcleo |
| Falhas | 0 | 0 |
| Reverter | 5 ms | 10 ms |

No arrasto pelo usuário as camadas ficam escondidas, então o custo cai para o do Nítido.

Fotos dos cantos ampliados em [`bancada-cantos/`](bancada-cantos/) (`*-cantos.png`, 8×). Elas são geradas pela `tools/Bancada`, que só mexe em janelas de teste criadas por ela mesma.

## Comportamento

- A região acompanha o tamanho ao redimensionar; janela maximizada fica sem região (opção para arredondar também); restaurar reaplica.
- Raio e acabamento mudam ao vivo.
- Janelas "sempre visíveis": as camadas sobem junto.
- Ignoradas: barra de tarefas, área de trabalho, janelas de ferramenta, tela cheia, janelas em outras áreas de trabalho virtuais, janelas que já têm região própria e processos excluídos.

## Segurança

Regiões **não somem** se o processo que as aplicou morrer. Por isso:

1. `%APPDATA%\Layerfold\regioes.txt` lista as janelas tocadas (hwnd, pid e classe — para não mexer em outra janela se o handle for reutilizado), gravado a cada mudança;
2. o **vigia** (`Layerfold.exe --vigia`, sem janela) espera o app terminar e desfaz o que ficou;
3. se nem o vigia rodar, a próxima abertura restaura;
4. encerramento normal e *Reverter tudo* removem tudo e apagam a lista.

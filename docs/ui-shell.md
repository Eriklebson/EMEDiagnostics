# Shell e Navegação

## Layout

Sidebar de 256px à esquerda, **recolhível para 64px** pelo botão ≪/≫ ao lado da marca. A área principal ocupa toda a largura restante da janela, com padding interno de 32px; não há margem externa nem limite central de largura.
Tudo construído em código C# (sem XAML de layout) em `MainWindow.xaml.cs`.

## Sidebar

6 itens de navegação:
| Item | Rota | Status |
|------|------|--------|
| Dashboard | `Dashboard()` | ✅ Funcional |
| Stress Test | `StressTestDashboard()` | ✅ Funcional |
| Modo Jogo | `GameCollectionPage()` | ✅ Funcional |
| Hardware | `Hardware()` | ✅ Funcional |
| Relatórios | `ReportsTablePageAsync()` | ✅ Funcional |
| Rede | `RedePageAsync()` | ✅ Funcional |
| Configurações | `Placeholder()` | ❌ Placeholder |

O botão de recolher (ao lado da marca) alterna a largura entre 256 px e 64 px. No modo recolhido os rótulos ficam ocultos, os itens exibem apenas o ícone centralizado com tooltip, a marca e a versão do rodapé são ocultadas e o ícone do botão alterna ≪/≫. O estado vale para toda a sessão.

## Theme (DesignTokens)

Cores do tema escuro:
- Fundo: `#0D0F10`
- Sidebar: `#080A0B`
- Cartão: `#17191A`
- Área interna: `#111314`
- Texto principal: `#F1F2F2`
- Texto secundário: `#8B9093`
- Acento principal: `#42D286`
- Informação/gráficos de GPU: `#43A8E5`
- Alerta térmico: `#FFB21C`
- Borda: `#2A2D2F`

O item ativo da sidebar recebe fundo elevado, texto claro e marcador verde na borda esquerda. Os cabeçalhos exibem o estado online/coleta, divisória e hierarquia tipográfica inspirada em painéis de telemetria.

O rodapé da sidebar permanece fixado na base e exibe a versão Windows com quatro partes, por exemplo `v1.2.0.0 • Release`.

## Páginas

### Dashboard
Abre com quatro cartões compactos de telemetria (CPU, GPU, memória e disco SSD) e três gráficos multissérie. O gráfico da CPU apresenta uso, CPU/CCD e PKG; o gráfico da GPU apresenta uso e temperatura; o gráfico do disco apresenta temperatura, leitura e escrita. Cada série possui cor, legenda, valor atual e preenchimento em gradiente sob a linha. O card inferior de armazenamento apresenta a capacidade real da unidade do sistema, dividida em espaço usado, livre e total, seguido do painel **Consumo monitorado** (total e decomposição por componente) e do bloco **FONTE**: entrega medida em watts, tomada ≈, eficiência ≈ e uso ≈ pela curva 80+ Platinum, tensão de entrada, temperaturas VRM/Case e ventoinha. Sem fonte digital ou com o iCUE ativo, o bloco exibe o motivo em âmbar.

Nos cartões de CPU e GPU, a linha principal distribui o percentual de uso à esquerda e as temperaturas em tipografia menor à direita. Em CPUs AMD com sensores equivalentes, `CPU` usa a leitura do CCD/Tdie e `PKG` usa Package ou Tctl/Tdie; em outros modelos são usados Core Average/Core e Package com fallback seguro. A GPU exibe sua temperatura principal. Sensores indisponíveis são representados por `—`.

Os quatro cartões principais exibem ainda a telemetria elétrica no formato `tensão | potência` (por exemplo, `1,24 V | 46,8 W`). Cada lado vem de um sensor real do respectivo componente; quando apenas uma leitura está disponível, o outro lado permanece como `—`. Não é feita estimativa de watts a partir de tensão isolada.

O painel inferior de armazenamento inclui `Consumo monitorado`, com total e decomposição de CPU, GPU, RAM, SSD e placa-mãe (`MB`). Quando uma fonte digital expõe potência total, essa leitura direta tem prioridade. Caso contrário, a interface identifica o resultado como soma parcial dos componentes monitorados, distinta do consumo real na tomada. O prefixo `≈` identifica valores derivados de um par confiável de tensão e corrente (`V × A`) do mesmo trilho.

Somente os valores térmicos recebem cor por faixa: verde abaixo de 60 °C, âmbar entre 60 °C e 79 °C e vermelho a partir de 80 °C.

### Stress Test
Cards compactos para CPU, GPU, memória e disco em grade responsiva (3 colunas em janelas largas, 2 a partir de 960 px e 1 abaixo disso), mais os cards **FONTE** e **PLACA-MÃE** — demonstrativos somente-leitura, sem participar do stress. O card FONTE mostra entrega, tomada ≈, eficiência ≈, uso ≈, temperaturas VRM/Case, ventoinha e tensão de entrada, além do **gráfico de potência** (entrega × tomada ≈, valores na legenda). O card PLACA-MÃE mostra o modelo da placa, as leituras CPU FAN / AIO PUMP / OPT FAN, os ventiladores de chassi individuais e o **gráfico de ventoinhas** (CPU FAN, AIO PUMP e média de chassi, escala fixa até 4000 RPM). Cada card de teste apresenta identificação, ações iniciar/parar, métricas reais específicas do componente, gráfico multissérie (130 px) e estado de execução. CPU mostra uso/CPU/PKG; GPU mostra uso/temperatura e agrupa VRAM total, usada e livre em um único bloco compacto; memória mostra usada/total/livre; disco mostra uso/leitura/escrita. Os textos dos blocos usam as cores das respectivas linhas, enquanto a legenda do gráfico evita repetir os valores. A ação global “Executar todos” aciona o teste combinado.

O card de ventoinhas da CPU exibe **CPU FAN**, **AIO PUMP** e **OPT FAN** — a bomba do watercooler fica no header AIO_PUMP (ex.: 3649 RPM) e o header CPU_OPT, quando vazio, mostra 0 RPM legitimamente.

A legenda multissérie da GPU permanece em uma única linha. Cada card possui seletor de duração independente e cronômetro no formato `decorrido/limite`, incluindo suporte ao limite ilimitado (`--:--:--`).

O cabeçalho do Stress Test inclui duração global (30 s, 1 min, 5 min, 10 min, 30 min, 1 h, ilimitado ou minutos personalizados). Durante o teste combinado, o mesmo botão muda para `Parar todos` e o seletor de duração é bloqueado.

O subtítulo de cada cartão identifica o hardware real detectado, e não ferramentas de benchmark de referência: modelo da CPU, modelo da GPU, módulo de memória físico e unidade de armazenamento.

### Modo Jogo
Tela de coleta passiva para partidas: mesmo seletor de duração do Stress Test (30 s a ilimitado, com personalização) no cabeçalho, com os botões **Iniciar coleta** e **Parar**, mas **sem executar nenhuma carga** — apenas registra os snapshots enquanto o jogo roda. A linha de estado mostra o cronômetro `decorrido/limite` (ou `--:--:--` no modo ilimitado) e o andamento (pronto/coletando/concluída/cancelada).

O conteúdo usa **os mesmos cards do Stress Test** — CPU (com fan card CPU FAN/AIO PUMP/OPT FAN), GPU (com GPU FAN e VRAM), Memória e Disco com blocos de métricas e gráficos, mais os cards demonstrativos **FONTE** e **PLACA-MÃE** — todos sem controles por card (a coleta é única, no cabeçalho) e na mesma grade responsiva de 3/2/1 colunas. Durante a coleta o app amostra a janela em primeiro plano a cada 2 s para identificar o **nome do jogo**, que é gravado no relatório e exibido no PDF. Ao parar ou estourar o tempo, salva relatório do tipo `Game` com o tempo realmente coletado, que aparece em Relatórios como "Modo Jogo" e no PDF com o rótulo "Modo Jogo (coleta)"; o envio automático ao servidor vale quando conectado. Relatórios com menos de 3 amostras não são salvos.

### Hardware
Grade 3x2 de inventário: Processador, Placa de vídeo, Memória, Placa-mãe, Armazenamento e Térmico. Cada cartão apresenta pares chave/valor provenientes da telemetria real e os atualiza continuamente. O card da placa-mãe agrega os sensores do Super I/O ou controlador embarcado associado ao modelo identificado. O sétimo card, **FONTE**, fica logo após a Placa-mãe e mostra entrega, tomada ≈, eficiência ≈, uso ≈, tensão de entrada, temperaturas VRM/Case e ventoinha (ou o status de indisponibilidade).

### Relatórios
Tabela única com colunas ID, Teste, Data, Duração, Pico térmico, Status e ações. A própria linha pode ser expandida e revela um painel integrado com seis métricas (carga média, clock médio, temperatura média, consumo de pico, throttling e erros) e um registro cronológico dos eventos. O botão PDF permanece independente.

### Rede

Quando a instalação atua como servidor principal, cada máquina remota possui um único card com estado online/histórico e seus relatórios recebidos aninhados. Máquinas offline permanecem consultáveis enquanto houver histórico salvo. O botão `PDF` gera a cópia em Documentos na primeira abertura e reutiliza o arquivo nas seguintes.

## Responsividade

- Dashboard: telemetria em 4 colunas no desktop, 2 em larguras intermediárias e 1 em janelas estreitas; gráficos e painéis inferiores também são empilhados.
- Stress Test: 3 colunas a partir de 1400 px de área útil, 2 a partir de 960 px e 1 coluna abaixo disso.
- Hardware: 3 colunas no desktop, 2 a partir de 448 px e 1 em larguras menores.
- Relatórios: a tabela preserva as 7 colunas e oferece rolagem horizontal em janelas estreitas.
- Os ícones de memória e PDF usam símbolos nativos do WinUI para evitar glifos ausentes exibidos como quadrados.

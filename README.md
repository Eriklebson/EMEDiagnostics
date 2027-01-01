# E.M.E Diagnostics

**Suíte profissional de diagnóstico, monitoramento e teste de estresse para PCs Windows** — com a identidade visual Cyber Dark do ecossistema E.M.E.

[![.NET](https://img.shields.io/badge/.NET-8.0-512BD4?logo=dotnet)](https://dotnet.microsoft.com/)
[![C#](https://img.shields.io/badge/C%23-12-239120?logo=csharp)](https://learn.microsoft.com/dotnet/csharp/)
[![WinUI 3](https://img.shields.io/badge/WinUI-3-0078D4?logo=windows)](https://learn.microsoft.com/windows/apps/winui/)
[![C++](https://img.shields.io/badge/C++-20-00599C?logo=cplusplus)](https://isocpp.org/)
[![DirectX 11](https://img.shields.io/badge/DirectX-11-00B4EF)](https://learn.microsoft.com/windows/win32/direct3d11/)
[![SQLite](https://img.shields.io/badge/SQLite-local-003B57?logo=sqlite)](https://www.sqlite.org/)
[![License](https://img.shields.io/badge/Licença-MIT-green)](LICENSE)

---

## Funcionalidades

| Recurso | Descrição | Status |
|---|---|---|
| **Dashboard** | Monitoramento em tempo real de CPU, GPU, RAM, disco, rede, fans e periféricos | ✅ |
| **Teste de CPU** | Estresse multithread com seletor de duração, gráfico de temperatura e uso, botão Parar | ✅ |
| **Teste de RAM** | Alocação progressiva em chunks de 256 MB até 100% da RAM disponível, com proteção de working set | ✅ |
| **Teste de GPU** | Motor nativo C++/DirectX 11 com compute shader contínuo e telemetria em tempo real | ✅ |
| **Teste de Armazenamento** | Escrita e leitura com `FILE_FLAG_NO_BUFFERING`, WriteThrough, 16 streams paralelos | ✅ |
| **Teste Combinado** | Dispara CPU + GPU + RAM + Storage (leitura) simultaneamente | ✅ |
| **Gráficos de Telemetria** | Chart em tempo real com valores reais (MB/s, °C, %) por sensor | ✅ |
| **Relatórios** | Banco SQLite local, exportação PDF (QuestPDF) com min/méd/máx por sensor | ✅ |
| **Tema Cyber Dark** | Paleta escura com acento verde-menta, inspirada no E.M.E Core | ✅ |

---

## Projetos da Solução

```
EME.Diagnostics.App             → WinUI 3, MVVM, DI (Principal)
├── EME.Diagnostics.Core          → Modelos e contratos de domínio
├── EME.Diagnostics.Hardware      → Coleta de sensores (LibreHardwareMonitor, WMI, API nativa)
├── EME.Diagnostics.Services      → Orquestração e casos de uso
├── EME.Diagnostics.Reporting     → Geração de relatórios PDF (QuestPDF)
├── EME.Diagnostics.GpuEngine     → Motor nativo C++/DirectX 11 (DLL)
├── EME.Diagnostics.Shared        → Constantes e tipos compartilhados
├── EME.HardwareDatabase          → Catálogo SQLite de hardware + mapeamento de sensores
└── EME.HardwareDatabase.Seeder   → Seeders (PCPartPicker, RightNow GPU, TechAPI CPU, referência)
```

## Instalação

### Pré-requisitos

- [.NET 8.0 SDK](https://dotnet.microsoft.com/download/dotnet/8.0) (8.0.422)
- Windows 10 (build 17763+) ou Windows 11
- Visual Studio 2022 (opcional, para compilar)

### Build

```powershell
# Clone
git clone https://github.com/Eriklebson/EMEDiagnostics.git
cd EMEDiagnostics

# Build completo (sem motor GPU)
dotnet build EMEDiagnostics.sln -c Release -p:Platform=x64 -p:SkipGpuEngine=true -p:AppxGeneratePriEnabled=false -p:MakePriExeFullPath=""

# Build com motor GPU (requer SDK do Windows 10 26100)
dotnet build EMEDiagnostics.sln -c Release -p:Platform=x64
```

> A build com `SkipGpuEngine=true` desativa o backend DirectX 11, mantendo apenas os testes de CPU, RAM e armazenamento.

---

## Arquitetura

Clean Architecture com 3 camadas + MVVM + SOLID.

```
EME.Diagnostics.App (WinExe - WinUI 3)
  ├── EME.Diagnostics.Core        (Class Library)
  ├── EME.Diagnostics.Hardware    (Class Library)
  ├── EME.Diagnostics.Services    (Class Library)
  ├── EME.Diagnostics.Reporting   (Class Library)
  ├── EME.Diagnostics.GpuEngine   (C++ DLL - DirectX 11)
  ├── EME.Diagnostics.Shared      (Class Library)
  ├── EME.HardwareDatabase        (Class Library)
  └── EME.HardwareDatabase.Seeder (Console App)
```

### Princípios

- **Core** não depende de UI nem infraestrutura.
- **Hardware**, **Services** e **Reporting** dependem apenas dos contratos em Core.
- A UI não acessa LibreHardwareMonitor, WMI, DirectX ou arquivos diretamente.
- Motores gráficos futuros implementam `IGpuStressEngine`; a UI não conhece DirectX, Vulkan ou OpenGL.
- Uso de `GlobalMemoryStatusEx` (P/Invoke) para precisão de RAM, sem depender de LHM.
- Coleção de sensores em background com snapshots imutáveis.

### Motor GPU

O backend DirectX 11 (`DirectX11GpuStressEngine`) executa um compute shader nativo e contínuo em buffers dedicados:
- Carga paralela configurável por nível de qualidade
- Medição de dispatches, tempo de execução, VRAM reservada e erros
- Detecção de remoção do dispositivo pelo driver
- Proteção térmica (desarme em 90 °C) e cancelamento seguro
- Sem dependência de cenas, modelos ou texturas externas

---

## Bancos de Dados

### Reports (`%LOCALAPPDATA%\EMEDiagnostics\reports.db`)

| Tabela | Descrição |
|--------|-----------|
| Reports | Relatórios de teste (tipo, duração, timestamp) |
| ReportEntries | Sensores coletados (mínimo, médio, máximo por sessão) |

### Hardware Database (`%PROGRAMDATA%\EME\HardwareDatabase\eme-hardware.db`)

Catálogo local com +105 mil registros de hardware para mapeamento de sensores:

| Tabela | Registros |
|--------|-----------|
| Motherboards | 5.046 |
| Memories | 3.527 |
| StorageDevices | 1.918 |
| PsuDevices | 2.129 |
| NetworkDevices | 517 |
| CpuSensorMappings | 21.597 |
| GpuSensorMappings | 1.208 |
| MotherboardSensorMappings | 1.561 |
| StorageSensorMappings | 7.672 |
| PsuSensorMappings | 40.451 |
| NetworkSensorMappings | 3.822 |

> Banco populado via seeders (RightNow GPU, TechAPI CPU, PCPartPicker dataset, dados de referência).

---

## Relatórios

Os resultados dos testes de estresse são salvos automaticamente ao finalizar e podem ser exportados em PDF (QuestPDF) com:
- Metadados do teste (tipo, duração, data/hora)
- Hardware detectado no momento do teste
- Tabela de sensores com valores mínimos, máximos e médios

---

## Sistema Visual

Padrão Cyber Dark herdado do ecossistema E.M.E:

| Papel | Cor |
|---|---|
| Fundo | `#0A0B0D` |
| Cartão | `#2A2D31` |
| Texto principal | `#E8E9EB` |
| Acento | `#4CCBA0` |
| Aviso | `#E6A030` |
| Perigo | `#E84D4D` |

---

## Histórico de Versões

### v1.8.0 (2027-01-01) — Modo Jogo e sidebar recolhível

| Tipo | Mudança |
|------|---------|
| 🎮 Modo Jogo | Nova tela de coleta passiva para partidas: mesma duração do Stress Test (30 s a ilimitado), sem carga, com os cards completos (CPU, GPU, Memória, Disco, FONTE e PLACA-MÃE) |
| 🕹️ Nome do jogo | Detecta a janela em primeiro plano durante a coleta e exibe `Jogo: ...` em "Informações do Teste" no PDF |
| 📄 PDF | Relatórios do tipo Game com rótulo "Modo Jogo (coleta)" e o tempo realmente coletado |
| 📚 Sidebar | Recolhível para 64 px com botão ≪/≫; itens exibem só o ícone com tooltip |
| ⚙️ Build | 0 erros, 0 warnings. v1.8.0 |

### v1.7.0 (2026-12-17) — Stress Test compacto e cards demonstrativos

| Tipo | Mudança |
|------|---------|
| ⚡ Fonte (PSU) | Card FONTE no Stress Test com gráfico de potência (entrega × tomada ≈) e métricas ao vivo |
| 🖥️ Placa-mãe | Novo card PLACA-MÃE demonstrativo com CPU FAN / AIO PUMP / OPT FAN e gráfico de ventoinhas |
| 📊 Stress Test | Cards compactos e grade responsiva de 3/2/1 colunas para caber em uma única tela |
| 🛠️ Correções | Status do Combined Test (gravava "Falha" mesmo com PASS), readout GPU FAN e exibição da AIO PUMP (bomba) |
| ⚙️ Build | 0 erros, 0 warnings. v1.7.0 |

### v1.6.0 (2026-12-17) — Telemetria da fonte e elétrica na dashboard

| Tipo | Mudança |
|------|---------|
| ⚡ Fonte (PSU) | Suporte a fontes digitais Corsair HXi/RMi (HX850i): entrega medida, tomada ≈, eficiência ≈, uso ≈, temperaturas e ventoinha na Dashboard e no Hardware |
| 📊 Dashboard | Tensão e potência (`V \| W`) nos cards de CPU/GPU/RAM/SSD e painel Consumo monitorado com decomposição por componente |
| 📄 PDF | Novo grupo **Fonte** (mín/méd/máx) renderizado como última seção dos relatórios |
| 🛡️ Segurança | Exportação de PDF liberada no Controlled Folder Access do Defender, mantendo a proteção anti-ransomware ativa |
| 🔧 Correções | Banco de hardware restaurado (WAL órfão) e build corrigido com Microsoft.WindowsAppSDK 1.8 (MSB4062) |
| ⚙️ Build | 0 erros, 0 warnings. v1.6.0 |

### v1.5.2 (2026-08-05) — Limpeza de recursos legados

| Tipo | Mudança |
|------|---------|
| 🧹 Limpeza | Removidos 103 arquivos e aproximadamente 40,5 MB do MedievalTown não utilizado |
| 🔥 GPU | Documentação alinhada ao compute shader DirectX 11 incorporado atual |
| ⚙️ Build | 0 erros, 0 warnings. v1.5.2 |

### v1.5.1 (2026-08-05) — Rede e relatórios remotos

| Tipo | Mudança |
|------|---------|
| 🌐 Rede | Relatórios recebidos aninhados no card da respectiva máquina, inclusive quando offline |
| 💾 Persistência | Histórico centralizado em `ProgramData`, com migração automática do armazenamento anterior |
| 📄 PDF | Cópia exportada aberta automaticamente e reutilizada nas consultas seguintes |
| ⚙️ Build | 0 erros, 0 warnings. v1.5.1 |

### v1.5.0 (2026-08-05) — Relatórios, temporizadores e hardware em tempo real

| Tipo | Mudança |
|------|---------|
| 🔥 Stress Test | Duração e cronômetro independentes por card, com suporte a execução ilimitada |
| 📊 Hardware | Cards atualizados continuamente e sensores Super I/O/Embedded Controller agregados à placa-mãe |
| 📄 Relatórios | Pico térmico, exclusão confirmada e reutilização do PDF salvo |
| 🔒 Instalador | Elevação administrativa reforçada por manifesto e `RUNASADMIN` |
| ⚙️ Build | 0 erros, 0 warnings. v1.5.0 |

### v1.4.0 (2026-08-05) — Telemetria avançada e Stress Test

| Tipo | Mudança |
|------|---------|
| 📊 Dashboard | Temperaturas CPU/PKG, SSD e gráficos multissérie com gradientes |
| 💾 Armazenamento | Capacidade usada, livre e total da unidade do sistema |
| 🔥 Stress Test | Métricas reais de CPU, GPU, VRAM, memória e disco |
| ⏱️ Controle | Duração de 30 s a 1 h, ilimitada ou personalizada e botão Parar todos |
| 📚 Documentação | Visão geral do sistema e módulo de rede documentados |
| ⚙️ Build | 0 erros, 0 warnings. v1.4.0 |

### v1.3.0 (2026-08-05) — Novo layout e responsividade

| Tipo | Mudança |
|------|---------|
| 🎨 Interface | Redesign Cyber Dark alinhado ao layout de referência |
| 📐 Responsividade | Grades adaptáveis no Dashboard, Stress Test e Hardware; tabela de Relatórios com rolagem horizontal |
| 📊 Relatórios | Collapse integrado, métricas detalhadas e exportação PDF independente |
| 🌐 Rede | Persistência de relatórios recebidos, descoberta LAN aprimorada e diagnóstico de conexão |
| 🛠️ Estabilidade | Correções de inicialização, navegação e recursos WinUI |
| ⚙️ Build | 0 erros, 0 warnings. v1.3.0 |

### v1.2.0 (2026-07-30) — Rede LAN, modo Servidor/Cliente

| Tipo | Mudança |
|------|---------|
| ✨ Feature | Novo projeto `EME.Diagnostics.Networking` — comunicação entre máquinas na LAN |
| ✨ Feature | Botão "Tornar Principal" — abre servidor HTTP `:+8500` para receber relatórios |
| ✨ Feature | Descoberta automática via UDP broadcast (porta 8432) |
| ✨ Feature | Clientes enviam PDF automaticamente após cada teste de estresse |
| ✨ Feature | Página "Rede" na sidebar com clientes online e relatórios recebidos |
| 📱 Mobile | Endpoints REST preparados para futuro app de celular |
| ⚙️ Build | 0 erros, 0 warnings. v1.2.0 |

### v1.1.0 (2026-07-30) — PASS/RECUSADO por throttling

| Tipo | Mudança |
|------|---------|
| ✨ Feature | Sistema PASS/RECUSADO — detecta throttling de CPU/GPU durante stress test |
| ✨ Feature | Resultado exibido em verde (PASS) ou vermelho (RECUSADO) nos cards e detalhes |
| ✨ Feature | Carimbo centralizado no PDF com resultado (borda colorida, semi-bold) |
| 🔧 Interno | `StressTestResult` enum com Pass, RecusadoCpu, RecusadoGpu, RecusadoCpuGpu |
| 🔧 Interno | `ComputeThrottlingResult()` — analisa clock da 1ª metade vs 2ª metade |
| 🗄️ Banco | Coluna `Result` na tabela `Reports` com migração automática |
| ⚙️ Build | 0 erros, 0 warnings. v1.1.0 |

### v1.0.2 (2026-07-30) — Documentação, instalador, PawnIO

| Tipo | Mudança |
|------|---------|
| 📚 Docs | Criada estrutura completa de documentação em `docs/` (8 arquivos + índice) |
| 🛠️ Build | AGENTS.md revisado com regras de build seguro, versionamento SemVer e README |
| 📦 Instalação | Banco SQLite (31MB) incluso no instalador, extraído em `%PROGRAMDATA%` |
| 📦 Instalação | PawnIO driver instalado automaticamente ao final da instalação |
| 🔧 Interno | Adicionado `DiagnosticLogger.cs` para logging de diagnóstico |
| 🔧 Interno | Permissão `users-modify` no diretório do banco de dados no instalador |
| ⚙️ Build | 0 erros, 0 warnings |

### v1.0.1 (2026-07-26) — Correção de detecção de hardware

| Tipo | Mudança |
|------|---------|
| 🐛 Correção | `InvalidCastException` ao ler propriedades `int?` do SQLite no `CpuRepository.GetByIdAsync<T>()` — `long` não era convertível para `Nullable<int>` via `Convert.ChangeType` |
| 🔒 Segurança | `app.manifest` alterado de `asInvoker` para `requireAdministrator` — LHM precisa de admin para enumerar sensores completos |
| 🧹 Limpeza | Removido logging diagnóstico em `%TEMP%` |
| ⚙️ Build | 0 erros, 0 warnings. Instalador v1.0.1.0 |

### v1.0.0 (2026-07-25) — Primeira release

| Tipo | Mudança |
|------|---------|
| ✨ Feature | Dashboard com monitoramento em tempo real de CPU, GPU, RAM, disco, fans |
| ✨ Feature | Teste de estresse multithread para CPU com gráfico de temperatura |
| ✨ Feature | Teste de RAM com alocação progressiva até 100% |
| ✨ Feature | Motor GPU nativo C++/DirectX 11 com cena procedural medieval (PBR, sombras, bloom) |
| ✨ Feature | Teste de armazenamento com `FILE_FLAG_NO_BUFFERING` e 16 streams paralelos |
| ✨ Feature | Teste combinado (CPU + GPU + RAM + Storage simultâneo) |
| ✨ Feature | Gráficos de telemetria em tempo real |
| ✨ Feature | Relatórios com banco SQLite local e exportação PDF (QuestPDF) |
| ✨ Feature | Banco de dados de hardware SQLite com seeders (GPUs, CPUs, sensor mappings) |
| ✨ Feature | Integração com dataset PCPartPicker (~105k registros: motherboards, RAM, storage, PSUs, network) |
| ✨ Feature | Mapeamento de sensores por SuperIO para motherboard |
| 🎨 UI | Tema Cyber Dark com paleta escura e acento verde-menta |

---

## Licença

MIT © 2026 Eriklebson

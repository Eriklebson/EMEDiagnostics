# Coleta de Hardware

Além dos sensores do LibreHardwareMonitor, a camada de hardware coleta a capacidade da unidade do sistema pelo Windows e publica `StorageUsedGb`, `StorageFreeGb` e `StorageTotalGb` no `HardwareSnapshot`.

A Dashboard também consulta os sensores brutos `Voltage` e `Power` por componente. CPU e GPU usam seus próprios dispositivos; RAM aceita leituras identificadas como DRAM, DIMM, Memory, VDDQ ou VDDIO nos controladores compatíveis; armazenamento usa apenas sensores expostos pelo próprio dispositivo. Potência não é estimada somente a partir da tensão, pois sem uma leitura de corrente não existe conversão confiável para watts. Valores não expostos pelo hardware são apresentados como `—`.

O resumo `Consumo monitorado` procura primeiro uma leitura total de fonte digital (`Total Power`, `Input Power` ou `PSU Power`). Sem uma fonte compatível, soma uma única leitura abrangente de CPU, GPU, cada módulo físico de RAM e cada unidade de armazenamento, priorizando Package/Total Board/Total para não contar subsensores do mesmo componente duas vezes. Quando não há `Power`, o sistema pode calcular `V × A` somente se tensão e corrente pertencerem ao mesmo dispositivo e ao mesmo trilho identificado; resultados assim recebem o prefixo `≈`. Pares auxiliares não sobrepostos de placa-mãe/controladores também podem entrar como `MB`. Trilhos de CPU, GPU e RAM são excluídos dessa parcela para evitar dupla contagem. Componentes sem corrente, perdas de conversão e consumo na tomada não são estimados.

## LibreHardwareMonitor

Wrapper em `EME.Diagnostics.Hardware.LibreHardwareMonitorService` que implementa `IHardwareMonitor`.

### Inicialização

1. `EnsureHardwareDatabase()` — cria/verifica banco em `C:\ProgramData\EME\HardwareDatabase\`
2. `Computer.Open()` — inicializa LHM com CPU, GPU, Memory, Motherboard, Storage habilitados
3. `CpuSensorMappingResolver.Load()` — carrega mapeamento de nomes de sensores (DB + JSON + hardcoded)

### Fonte digital (PSU)

- O grupo `CorsairPsuGroup` (LHM 0.9.6, namespace `Hardware.Psu.Corsair`) é instanciado **fora do `Computer`** (`EnsurePsuGroup()`), para que uma falha de comunicação com a fonte **não derrube** a inicialização geral dos sensores.
- Enquanto não há grupo, nova tentativa é feita a cada 30 s. O resultado é publicado em `HardwareSnapshot.PsuStatus`: `ok`, `iCUE ativo — feche o iCUE para ler a fonte`, `Nenhuma fonte digital detectada` ou `Fonte indisponível: ...`.
- **Retenção do último valor bom**: leituras nulas ou zeradas (transientes do barramento HID, ex.: `Total watts` = 0) **não sobrescrevem** o último valor válido conhecido — o sensor mantém o último bom até chegar informação nova. Aplica-se a potência, tensão, corrente e temperatura da fonte (ventoinha e uptime não, pois 0 é legítimo).
- Sensores comprovados na Corsair HX850i: `Total watts`/`Total Output` (entrega ao PC), `Input` (tensão de entrada AC), `VRM`/`Case` (°C), fan `Case` (RPM), trilhos +12V/+5V/+3.3V (V, A, W), uptime e modo OCP.
- `PsuMetrics` (em `EME.Diagnostics.Core`) deriva as métricas aproximadas: `LoadPercent` ≈ saída ÷ nominal (capacidade extraída do nome, ex.: `HX850i` → 850), `EfficiencyPercent` ≈ curva mínima 80+ Platinum interpolada e `WallWatts` ≈ saída ÷ eficiência. A HX850i **não implementa** o comando `IN_AMPS`, portanto o consumo da tomada **não é medido** — apenas estimado (exibir sempre com `≈`).
- Enquanto o iCUE está com o dispositivo, o grupo nem é criado; se o iCUE abrir depois, as leituras podem ficar nulas até ele fechar ou o app reiniciar (ver `known-issues.md`).

### Captura (CaptureAsync)

- Enumera todos os hardwares recursivamente
- Chama `hardware.Update()` em cada um
- Detecta CPU via `DetectCpu(cpu.Name)` — resolve vendor via DB ou JSON config ou hardcoded
- Monta `HardwareSnapshot` imutável com CPU, GPU, RAM, Storage, Fans, dispositivos brutos

Na página Hardware, o card da placa-mãe combina a identidade do dispositivo `Motherboard` com os sensores de seus controladores filhos `SuperIO` e `EmbeddedController` (por exemplo, Nuvoton e ITE). Isso é necessário porque o dispositivo principal normalmente não expõe leituras diretamente. Temperaturas e ventoinhas têm prioridade visual, seguidas das tensões disponíveis.

Os valores dos seis cards de inventário são atualizados a cada novo `HardwareSnapshot`, sem reconstruir a página ou perder a posição de rolagem.

### Sensor Mapping

O `CpuSensorMappingResolver` resolve nomes de sensores com fallback em cascata:
1. Arquitetura específica (JSON `cpu-sensors-mapping.json`)
2. Vendor default (JSON `vendor_defaults`)
3. Hardcoded (AMD: Core (Tctl/Tdie) + CPU Package; Intel: CPU Package + CPU Package)
4. Final fallback: "Core (Tctl/Tdie)" para temp, "CPU Package" para power

### PawnIO Driver

LHM 0.9.6+ requer PawnIO driver instalado no sistema para acesso ring 0 (SMU/MSR).
Sem PawnIO: Load e Voltagem funcionam, mas Temperatura/Potência/Clock retornam 0.
PawnIO é instalado pelo `PawnIO_setup.exe` incluso no instalador (executado via `CurStepChanged` no Inno Setup).

Arquivo de configuração: `config/cpu-sensors-mapping.json` (28 arquiteturas, fallbacks por vendor).

## HardwareSnapshot

```csharp
record HardwareSnapshot(
    DateTimeOffset CapturedAt,
    ComponentMetric Cpu,        // Name, Usage, Temperature, Clock, Power
    ComponentMetric Gpu,        // Name, Usage, Temperature, Clock, Power
    double MemoryUsedGb,
    double MemoryTotalGb,
    double? MemoryTemperature,
    double? StorageTemperature,
    double? StorageLoad,
    double? StorageReadMBs,
    double? StorageWriteMBs,
    IReadOnlyList<FanMetric> Fans,
    IReadOnlyList<HardwareDeviceSnapshot> Devices);
```

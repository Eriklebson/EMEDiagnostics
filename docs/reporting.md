# Relatórios

## Fluxo

1. Stress test coleta snapshots via `StressDataCollector.AddSample(snapshot)`
2. Ao final, `StressDataCollector.SaveReportAsync(duration, status)` agrega min/max/avg por sensor
3. Salvo em SQLite via `ReportRepository`
4. Página de Relatórios lista via `GetAllReportsAsync()`
5. "Exportar PDF" → `ReportService.ExportPdfAsync()` → QuestPDF

## Modelos

```csharp
enum ReportTestType { Cpu, Gpu, Memory, Storage, Combined, Game }

record StressReportSummary(long Id, DateTime CreatedAt, ReportTestType TestType,
    TimeSpan Duration, string Status, int EntryCount);

record StressReportDetail(long Id, DateTime CreatedAt, ReportTestType TestType,
    TimeSpan Duration, string Status, string? CpuName, string? GpuName,
    double MemoryTotalGb, string? StorageName, IReadOnlyList<ReportEntry> Entries,
    string Result, string? GameName);

record ReportEntry(string Component, string SensorName, string Unit,
    double? MinValue, double? MaxValue, double? AvgValue);
```

`Game` corresponde ao **Modo Jogo**: coleta passiva sem carga de stress, com o tempo realmente coletado gravado em `Duration`; o PDF usa o rótulo "Modo Jogo (coleta)".

## PDF (QuestPDF)

Gerado em A4 com Community License. Inclui:
- Header com tipo de teste e data
- Resumo do hardware (CPU, GPU, RAM, Storage)
- Tabelas de sensores agrupados por componente (CPU, GPU, RAM, etc.)
- Quando uma fonte digital está disponível, o grupo **Fonte** é registrado (Entrega, Tomada ≈, Eficiência ≈, Uso ≈, Entrada, VRM, Case, Ventoinha) e renderizado **por último**, após todos os demais grupos
- Relatórios do Modo Jogo exibem a linha **`Jogo: ...`** em "Informações do Teste": o nome é detectado amostrando a janela em primeiro plano a cada2 s durante a coleta (título da janela, ou nome do processo quando sem título), ignorando o próprio app e o explorer; vence a janela com maior tempo em primeiro plano. O campo `GameName` é gravado na coluna `GameName` do SQLite (migração `ALTER TABLE` idempotente).

## UI (Relatórios)

- A tabela apresenta ID, teste, data, duração, pico térmico, status e ações.
- Um clique na linha abre ou fecha o painel integrado de detalhes.
- O painel expandido mostra seis métricas resumidas e o registro cronológico do teste.
- O botão PDF é independente do collapse, exporta o documento para `Documents\EMEDiagnostics` e abre o arquivo automaticamente no visualizador padrão do Windows. Se aquele relatório já possuir um PDF salvo, o arquivo mais recente é apenas aberto novamente, sem uma nova geração.
- A coluna Pico térmico usa o maior `MaxValue` entre as entradas de temperatura salvas no relatório.
- O botão de lixeira exclui o relatório local após confirmação e atualiza a tabela.
- Em janelas estreitas, a tabela conserva as colunas e disponibiliza rolagem horizontal.

using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using EME.Diagnostics.Core.Models;
using EME.Diagnostics.Core.Services;
using EME.Diagnostics.Networking;
using EME.Diagnostics.Networking.Models;
using EME.Diagnostics.Services;

namespace EME.Diagnostics.App.ViewModels;

public partial class MainViewModel : ObservableObject, IDisposable
{
    private readonly IHardwareMonitor _hardware;
    private readonly ICpuStressEngine _cpuStressEngine;
    private readonly IGpuStressEngine _gpuStressEngine;
    private readonly IMemoryStressEngine _memoryStressEngine;
    private readonly IStorageStressEngine _storageStressEngine;
    private readonly IReportRepository _reportRepository;
    private readonly IReportService _reportService;
    private readonly GpuVramTest _vramTest = new();
    private readonly StressDataCollector _dataCollector;
    private readonly ServerService _serverService;
    private readonly ClientService _clientService;
    private readonly PeriodicTimer _timer = new(TimeSpan.FromSeconds(1));
    private readonly CancellationTokenSource _cancellation = new();
    private CancellationTokenSource? _cpuStressCancellation;
    private CancellationTokenSource? _gpuStressCancellation;
    private CancellationTokenSource? _memoryStressCancellation;
    private CancellationTokenSource? _storageStressCancellation;
    private CancellationTokenSource? _vramTestCancellation;

    private string _currentPage = "Dashboard";
    private HardwareSnapshot _snapshot = HardwareSnapshot.Empty;
    private string _status = "Inicializando sensores...";
    private CpuStressMetrics? _cpuStressMetrics;
    private StressStatus _cpuStressStatus = StressStatus.NotStarted;
    private GpuStressMetrics? _gpuStressMetrics;
    private StressStatus _gpuStressStatus = StressStatus.NotStarted;
    private VramTestMetrics? _vramTestMetrics;
    private StressStatus _vramTestStatus = StressStatus.NotStarted;
    private MemoryStressMetrics? _memoryStressMetrics;
    private StressStatus _memoryStressStatus = StressStatus.NotStarted;
    private StorageStressMetrics? _storageStressMetrics;
    private StressStatus _storageStressStatus = StressStatus.NotStarted;
    private StorageTestMode _storageStressMode = StorageTestMode.Write;
    private StressStatus _combinedStressStatus = StressStatus.NotStarted;
    private CancellationTokenSource? _combinedStressCancellation;
    private StressStatus _gameCollectionStatus = StressStatus.NotStarted;
    private TimeSpan _gameCollectionElapsed;
    private CancellationTokenSource? _gameCollectionCancellation;

    public string CurrentPage { get => _currentPage; private set => SetProperty(ref _currentPage, value); }
    public HardwareSnapshot Snapshot { get => _snapshot; private set => SetProperty(ref _snapshot, value); }
    public string Status { get => _status; private set => SetProperty(ref _status, value); }
    public CpuStressMetrics? CpuStressMetrics { get => _cpuStressMetrics; private set => SetProperty(ref _cpuStressMetrics, value); }
    public StressStatus CpuStressStatus { get => _cpuStressStatus; private set => SetProperty(ref _cpuStressStatus, value); }
    public GpuStressMetrics? GpuStressMetrics { get => _gpuStressMetrics; private set => SetProperty(ref _gpuStressMetrics, value); }
    public StressStatus GpuStressStatus { get => _gpuStressStatus; private set => SetProperty(ref _gpuStressStatus, value); }
    public VramTestMetrics? VramTestMetrics { get => _vramTestMetrics; private set => SetProperty(ref _vramTestMetrics, value); }
    public StressStatus VramTestStatus { get => _vramTestStatus; private set => SetProperty(ref _vramTestStatus, value); }
    public MemoryStressMetrics? MemoryStressMetrics { get => _memoryStressMetrics; private set => SetProperty(ref _memoryStressMetrics, value); }
    public StressStatus MemoryStressStatus { get => _memoryStressStatus; private set => SetProperty(ref _memoryStressStatus, value); }
    public StorageStressMetrics? StorageStressMetrics { get => _storageStressMetrics; private set => SetProperty(ref _storageStressMetrics, value); }
    public StressStatus StorageStressStatus { get => _storageStressStatus; private set => SetProperty(ref _storageStressStatus, value); }
    public StorageTestMode StorageStressMode { get => _storageStressMode; private set => SetProperty(ref _storageStressMode, value); }
    public StressStatus GameCollectionStatus { get => _gameCollectionStatus; private set => SetProperty(ref _gameCollectionStatus, value); }
    public TimeSpan GameCollectionElapsed { get => _gameCollectionElapsed; private set => SetProperty(ref _gameCollectionElapsed, value); }
    public StressStatus CombinedStressStatus { get => _combinedStressStatus; private set => SetProperty(ref _combinedStressStatus, value); }
    public List<StressReportSummary> SavedReports { get; private set; } = [];
    public string GpuBackendName => _gpuStressEngine.BackendName;
    public bool IsGpuStressAvailable => _gpuStressEngine.IsAvailable;
    public bool IsVramTestAvailable => _vramTest.IsAvailable;

    public bool IsServerMode => _serverService.IsRunning;
    public bool IsClientConnected => _clientService.IsConnected;
    public string? ConnectedServerName => _clientService.ConnectedServer?.HostName;
    public IReadOnlyList<RemoteMachineInfo> ConnectedClients => _serverService.Clients;
    public IReadOnlyList<RemoteReportInfo> ReceivedReports => _serverService.Reports;

    public MainViewModel(IHardwareMonitor hardware, ICpuStressEngine cpuStressEngine, IGpuStressEngine gpuStressEngine, IMemoryStressEngine memoryStressEngine, IStorageStressEngine storageStressEngine, IReportRepository reportRepository, IReportService reportService, StressDataCollector dataCollector, ServerService serverService, ClientService clientService)
    {
        _hardware = hardware;
        _cpuStressEngine = cpuStressEngine;
        _gpuStressEngine = gpuStressEngine;
        _memoryStressEngine = memoryStressEngine;
        _storageStressEngine = storageStressEngine;
        _reportRepository = reportRepository;
        _reportService = reportService;
        _dataCollector = dataCollector;
        _serverService = serverService;
        _clientService = clientService;
        _cpuStressEngine.MetricsUpdated += OnCpuStressMetricsUpdated;
        _gpuStressEngine.MetricsUpdated += OnGpuStressMetricsUpdated;
        _memoryStressEngine.MetricsUpdated += OnMemoryStressMetricsUpdated;
        _storageStressEngine.MetricsUpdated += OnStorageStressMetricsUpdated;
        _vramTest.MetricsUpdated += OnVramTestMetricsUpdated;
        _serverService.ClientsChanged += (_, _) => { OnPropertyChanged(nameof(ConnectedClients)); OnPropertyChanged(nameof(IsServerMode)); };
        _serverService.ReportsChanged += (_, _) => { OnPropertyChanged(nameof(ReceivedReports)); };
        _clientService.ServerConnected += (_, _) => { OnPropertyChanged(nameof(IsClientConnected)); OnPropertyChanged(nameof(ConnectedServerName)); Status = $"Conectado ao servidor {_clientService.ConnectedServer?.HostName}"; };
        _clientService.ServerDisconnected += (_, _) => { OnPropertyChanged(nameof(IsClientConnected)); OnPropertyChanged(nameof(ConnectedServerName)); Status = "Desconectado do servidor."; };
    }

    public async Task StartAsync()
    {
        await _reportRepository.InitializeAsync();
        await RefreshAsync();
        _ = RefreshLoopAsync(_cancellation.Token);
        _ = _clientService.StartDiscoveryAsync(_cancellation.Token);
    }

    public async Task StartServerAsync()
    {
        await _serverService.StartAsync(_cancellation.Token);
        OnPropertyChanged(nameof(IsServerMode));
        OnPropertyChanged(nameof(ConnectedClients));
        Status = $"Servidor iniciado na porta {NetworkConstants.ServerPort} — outras máquinas podem se conectar.";
    }

    public void StopServer()
    {
        _serverService.Stop();
        OnPropertyChanged(nameof(IsServerMode));
        Status = "Servidor parado.";
    }

    private async Task AutoSendReportToServer(long reportId)
    {
        NetDiagnostics.Log($"AutoSendReportToServer called: reportId={reportId}, IsConnected={_clientService.IsConnected}, Server={_clientService.ConnectedServer?.HostName}");

        if (reportId <= 0)
        {
            NetDiagnostics.Log($"reportId={reportId} <= 0, skipping");
            Status = "Relatório vazio — nada a enviar para o servidor.";
            return;
        }

        if (!_clientService.IsConnected)
        {
            NetDiagnostics.Log("Client not connected, skipping send");
            Status = "Não conectado a nenhum servidor — relatório salvo apenas localmente.";
            return;
        }

        try
        {
            var detail = await _reportRepository.GetReportAsync(reportId);
            if (detail == null)
            {
                NetDiagnostics.Log($"Report #{reportId} not found in local DB");
                Status = $"Relatório #{reportId} não encontrado no banco local.";
                return;
            }

            NetDiagnostics.Log($"Loaded report: type={detail.TestType}, status={detail.Status}, result={detail.Result}");

            var docs = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "EMEDiagnostics");
            Directory.CreateDirectory(docs);
            var pdfPath = Path.Combine(docs, $"Relatorio_{reportId}_{DateTime.Now:yyyy-MM-dd_HHmmss}.pdf");
            await _reportService.ExportPdfAsync(reportId, pdfPath);
            NetDiagnostics.Log($"PDF generated at {pdfPath}");

            Status = $"Enviando relatório {detail.TestType} para {_clientService.ConnectedServer?.HostName}...";

            var sent = await _clientService.SendReportAsync(
                pdfPath,
                detail.TestType.ToString(),
                detail.Duration.ToString(@"hh\:mm\:ss"),
                detail.Status,
                detail.Result);

            NetDiagnostics.Log($"Send result: {sent}");

            Status = sent
                ? $"Relatório {detail.TestType} enviado para {_clientService.ConnectedServer?.HostName}."
                : $"Falha ao enviar relatório para {_clientService.ConnectedServer?.HostName}. Verifique se o servidor está online.";

            try { File.Delete(pdfPath); } catch { }
        }
        catch (Exception ex)
        {
            NetDiagnostics.Log($"Exception in AutoSendReportToServer: {ex.GetType().Name}: {ex.Message}");
            Status = $"Erro ao enviar relatório: {ex.Message}";
        }
    }

    [RelayCommand]
    private void Navigate(string? page)
    {
        if (!string.IsNullOrWhiteSpace(page)) CurrentPage = page;
    }

    [RelayCommand]
    private async Task RefreshAsync()
    {
        try
        {
            var snapshot = await _hardware.CaptureAsync(_cancellation.Token);
            var mem = GetMemoryStatus();
            var usedGb = (mem.ullTotalPhys - mem.ullAvailPhys) / (1024.0 * 1024.0 * 1024.0);
            var totalGb = mem.ullTotalPhys / (1024.0 * 1024.0 * 1024.0);
            Snapshot = snapshot with { MemoryUsedGb = usedGb, MemoryTotalGb = totalGb, MemoryTemperature = snapshot.MemoryTemperature, StorageTemperature = snapshot.StorageTemperature, StorageLoad = snapshot.StorageLoad, StorageReadMBs = snapshot.StorageReadMBs, StorageWriteMBs = snapshot.StorageWriteMBs };
            if (_dataCollector.IsCollecting) _dataCollector.AddSample(Snapshot);
            Status = $"Dados atualizados às {Snapshot.CapturedAt:HH:mm:ss}";
        }
        catch (Exception ex) { Status = $"Sensores indisponíveis: {ex.Message}"; }
    }

    public async Task StartCpuStressAsync(TimeSpan duration, bool saveReport = true)
    {
        if (CpuStressStatus == StressStatus.Running) return;

        _cpuStressCancellation?.Dispose();
        _cpuStressCancellation = CancellationTokenSource.CreateLinkedTokenSource(_cancellation.Token);
        CpuStressMetrics = new CpuStressMetrics(TimeSpan.Zero, duration, 0, Environment.ProcessorCount, 0);
        CpuStressStatus = StressStatus.Running;
        Status = $"Teste de CPU iniciado com {Environment.ProcessorCount} workers.";
        if (saveReport) _dataCollector.StartCollecting(ReportTestType.Cpu);

        try
        {
            await _cpuStressEngine.RunAsync(
                new CpuStressOptions(duration, Environment.ProcessorCount),
                _cpuStressCancellation.Token);
            CpuStressStatus = StressStatus.Completed;
            Status = "Teste de CPU concluído com sucesso.";
            if (saveReport) { var id = await _dataCollector.SaveReportAsync(duration, "Concluído"); await AutoSendReportToServer(id); }
        }
        catch (OperationCanceledException)
        {
            CpuStressStatus = StressStatus.Cancelled;
            Status = "Teste de CPU cancelado.";
            if (saveReport) { var id = await _dataCollector.SaveReportAsync(duration, "Cancelado"); await AutoSendReportToServer(id); }
        }
        catch (Exception exception)
        {
            CpuStressStatus = StressStatus.Failed;
            Status = $"Falha no teste de CPU: {exception.Message}";
            if (saveReport) { var id = await _dataCollector.SaveReportAsync(duration, "Falha"); await AutoSendReportToServer(id); }
        }
    }

    public void StopCpuStress() => _cpuStressCancellation?.Cancel();

    public async Task StartGpuStressAsync(TimeSpan duration, int qualityLevel = 2, bool saveReport = true)
    {
        if (GpuStressStatus == StressStatus.Running) return;

        _gpuStressCancellation?.Dispose();
        _gpuStressCancellation = CancellationTokenSource.CreateLinkedTokenSource(_cancellation.Token);
        GpuStressMetrics = new GpuStressMetrics(TimeSpan.Zero, duration, 0, 0, 0, 0, 0);
        GpuStressStatus = StressStatus.Running;
        var qualityNames = new[] { "Baixa", "Média", "Alta", "Ultra" };
        var qualityName = qualityNames[Math.Clamp(qualityLevel, 0, 3)];
        Status = $"Teste de GPU iniciado ({qualityName}) com {_gpuStressEngine.BackendName} — modo contínuo.";
        if (saveReport) _dataCollector.StartCollecting(ReportTestType.Gpu);

        try
        {
            await _gpuStressEngine.StartAsync(new GpuStressOptions(duration, 1600, 900, 0, 15, qualityLevel), _gpuStressCancellation.Token);
            GpuStressStatus = StressStatus.Completed;
            Status = "Teste de GPU concluído com sucesso.";
            if (saveReport) { var id = await _dataCollector.SaveReportAsync(duration, "Concluído"); await AutoSendReportToServer(id); }
        }
        catch (OperationCanceledException)
        {
            GpuStressStatus = StressStatus.Cancelled;
            Status = Snapshot.Gpu.Temperature is >= 90
                ? "Teste de GPU interrompido pela proteção térmica (90 °C)."
                : "Teste de GPU cancelado.";
            if (saveReport) { var id = await _dataCollector.SaveReportAsync(duration, "Cancelado"); await AutoSendReportToServer(id); }
        }
        catch (Exception exception)
        {
            GpuStressStatus = StressStatus.Failed;
            Status = $"Falha no teste de GPU: {exception.Message}";
            if (saveReport) { var id = await _dataCollector.SaveReportAsync(duration, "Falha"); await AutoSendReportToServer(id); }
        }
    }

    public void StopGpuStress()
    {
        GpuStressStatus = StressStatus.Cancelling;
        Status = "Cancelando... aguardando parada do motor gráfico.";
        _gpuStressCancellation?.Cancel();
    }

    public async Task StartVramTestAsync()
    {
        if (VramTestStatus == StressStatus.Running) return;

        _vramTestCancellation?.Dispose();
        _vramTestCancellation = CancellationTokenSource.CreateLinkedTokenSource(_cancellation.Token);
        VramTestMetrics = new VramTestMetrics(TimeSpan.Zero, 0, 0, 0, 0);
        VramTestStatus = StressStatus.Running;
        Status = "Teste de VRAM iniciado — escrevendo e verificando padrões na memória de vídeo...";

        try
        {
            await _vramTest.RunTestAsync(_vramTestCancellation.Token);
            VramTestStatus = StressStatus.Completed;
            Status = "Teste de VRAM concluído sem erros.";
        }
        catch (OperationCanceledException)
        {
            VramTestStatus = StressStatus.Cancelled;
            Status = "Teste de VRAM cancelado.";
        }
        catch (Exception exception)
        {
            VramTestStatus = exception.Message.Contains("erro(s)")
                ? StressStatus.Failed
                : StressStatus.Failed;
            Status = $"Falha no teste de VRAM: {exception.Message}";
        }
    }

    public void StopVramTest()
    {
        VramTestStatus = StressStatus.Cancelling;
        Status = "Cancelando teste de VRAM...";
        _vramTestCancellation?.Cancel();
        _vramTest.Stop();
    }

    public async Task StartMemoryStressAsync(TimeSpan duration, int sizeMb = 0, bool saveReport = true)
    {
        if (MemoryStressStatus == StressStatus.Running) return;

        if (sizeMb <= 0) sizeMb = GetDefaultMemorySize();
        _memoryStressCancellation?.Dispose();
        _memoryStressCancellation = CancellationTokenSource.CreateLinkedTokenSource(_cancellation.Token);
        MemoryStressMetrics = new MemoryStressMetrics(TimeSpan.Zero, duration, 0, sizeMb, 0, 0);
        MemoryStressStatus = StressStatus.Running;
        Status = $"Teste de RAM iniciado — {sizeMb} MB com {Environment.ProcessorCount} threads.";
        if (saveReport) _dataCollector.StartCollecting(ReportTestType.Memory);

        try
        {
            await _memoryStressEngine.RunAsync(
                new MemoryStressOptions(duration, sizeMb),
                _memoryStressCancellation.Token);
            MemoryStressStatus = StressStatus.Completed;
            Status = "Teste de RAM concluído com sucesso.";
            if (saveReport) { var id = await _dataCollector.SaveReportAsync(duration, "Concluído"); await AutoSendReportToServer(id); }
        }
        catch (OperationCanceledException)
        {
            MemoryStressStatus = StressStatus.Cancelled;
            Status = "Teste de RAM cancelado.";
            if (saveReport) { var id = await _dataCollector.SaveReportAsync(duration, "Cancelado"); await AutoSendReportToServer(id); }
        }
        catch (Exception exception)
        {
            MemoryStressStatus = StressStatus.Failed;
            Status = $"Falha no teste de RAM: {exception.Message}";
            if (saveReport) { var id = await _dataCollector.SaveReportAsync(duration, "Falha"); await AutoSendReportToServer(id); }
        }
    }

    public void StopMemoryStress()
    {
        MemoryStressStatus = StressStatus.Cancelling;
        Status = "Cancelando teste de RAM...";
        _memoryStressCancellation?.Cancel();
    }

    public async Task StartStorageWriteStressAsync(TimeSpan duration, bool saveReport = true)
    {
        if (StorageStressStatus == StressStatus.Running) return;

        _storageStressCancellation?.Dispose();
        _storageStressCancellation = CancellationTokenSource.CreateLinkedTokenSource(_cancellation.Token);
        StorageStressMetrics = new StorageStressMetrics(TimeSpan.Zero, duration, 0, 0, 0, 0);
        StorageStressMode = StorageTestMode.Write;
        StorageStressStatus = StressStatus.Running;
        Status = "Teste de Escrita iniciado — 4096 MB com 16 streams, WriteThrough.";
        if (saveReport) _dataCollector.StartCollecting(ReportTestType.Storage);

        try
        {
            var tempDir = Path.Combine(Path.GetTempPath(), "EMEDiagnostics");
            Directory.CreateDirectory(tempDir);
            await _storageStressEngine.RunAsync(
                new StorageStressOptions(duration, 4096, tempDir, StorageTestMode.Write),
                _storageStressCancellation.Token);
            StorageStressStatus = StressStatus.Completed;
            Status = "Teste de Escrita concluído.";
            if (saveReport) { var id = await _dataCollector.SaveReportAsync(duration, "Concluído"); await AutoSendReportToServer(id); }
        }
        catch (OperationCanceledException)
        {
            StorageStressStatus = StressStatus.Cancelled;
            Status = "Teste de Escrita cancelado.";
            if (saveReport) { var id = await _dataCollector.SaveReportAsync(duration, "Cancelado"); await AutoSendReportToServer(id); }
        }
        catch (Exception exception)
        {
            StorageStressStatus = StressStatus.Failed;
            Status = $"Falha no teste de Escrita: {exception.Message}";
            if (saveReport) { var id = await _dataCollector.SaveReportAsync(duration, "Falha"); await AutoSendReportToServer(id); }
        }
    }

    public async Task StartStorageReadStressAsync(TimeSpan duration, bool saveReport = true)
    {
        if (StorageStressStatus == StressStatus.Running) return;

        _storageStressCancellation?.Dispose();
        _storageStressCancellation = CancellationTokenSource.CreateLinkedTokenSource(_cancellation.Token);
        StorageStressMetrics = new StorageStressMetrics(TimeSpan.Zero, duration, 0, 0, 0, 0);
        StorageStressMode = StorageTestMode.Read;
        StorageStressStatus = StressStatus.Running;
        Status = "Teste de Leitura iniciado — 4096 MB com 16 streams, NO_BUFFERING.";
        if (saveReport) _dataCollector.StartCollecting(ReportTestType.Storage);

        try
        {
            var tempDir = Path.Combine(Path.GetTempPath(), "EMEDiagnostics");
            Directory.CreateDirectory(tempDir);
            await _storageStressEngine.RunAsync(
                new StorageStressOptions(duration, 4096, tempDir, StorageTestMode.Read),
                _storageStressCancellation.Token);
            StorageStressStatus = StressStatus.Completed;
            Status = "Teste de Leitura concluído.";
            if (saveReport) { var id = await _dataCollector.SaveReportAsync(duration, "Concluído"); await AutoSendReportToServer(id); }
        }
        catch (OperationCanceledException)
        {
            StorageStressStatus = StressStatus.Cancelled;
            Status = "Teste de Leitura cancelado.";
            if (saveReport) { var id = await _dataCollector.SaveReportAsync(duration, "Cancelado"); await AutoSendReportToServer(id); }
        }
        catch (Exception exception)
        {
            StorageStressStatus = StressStatus.Failed;
            Status = $"Falha no teste de Leitura: {exception.Message}";
            if (saveReport) { var id = await _dataCollector.SaveReportAsync(duration, "Falha"); await AutoSendReportToServer(id); }
        }
    }

    public void StopStorageStress()
    {
        StorageStressStatus = StressStatus.Cancelling;
        var modeName = StorageStressMode == StorageTestMode.Write ? "Escrita" : "Leitura";
        Status = $"Cancelando teste de {modeName}...";
        _storageStressCancellation?.Cancel();
    }

    public async Task StartCombinedStressAsync(TimeSpan duration)
    {
        if (CombinedStressStatus == StressStatus.Running) return;

        _combinedStressCancellation?.Dispose();
        _combinedStressCancellation = CancellationTokenSource.CreateLinkedTokenSource(_cancellation.Token);
        CombinedStressStatus = StressStatus.Running;
        Status = "Combined Test iniciado — todos os componentes sob carga simultânea.";
        _dataCollector.StartCollecting(ReportTestType.Combined);

        try
        {
            var tasks = new List<Task>
            {
                Task.Run(() => StartCpuStressAsync(duration, saveReport: false)),
                Task.Run(() => StartGpuStressAsync(duration, saveReport: false)),
                Task.Run(() => StartMemoryStressAsync(duration, saveReport: false)),
                Task.Run(() => StartStorageReadStressAsync(duration, saveReport: false)),
            };

            await Task.WhenAll(tasks).ConfigureAwait(false);
            CombinedStressStatus = StressStatus.Completed;
            Status = "Combined Test concluído.";
        }
        catch (OperationCanceledException)
        {
            CombinedStressStatus = StressStatus.Cancelled;
            Status = "Combined Test cancelado.";
        }
        catch (Exception exception)
        {
            CombinedStressStatus = StressStatus.Failed;
            Status = $"Falha no Combined Test: {exception.Message}";
        }
        finally
        {
            var status = CombinedStressStatus switch
            {
                StressStatus.Completed => "Concluído",
                StressStatus.Cancelled => "Cancelado",
                _ => "Falha"
            };
            var id = await _dataCollector.SaveReportAsync(duration, status);
            await AutoSendReportToServer(id);
        }
    }

    public void StopCombinedStress()
    {
        CombinedStressStatus = StressStatus.Cancelling;
        Status = "Cancelando Combined Test...";
        _combinedStressCancellation?.Cancel();
        StopCpuStress();
        StopGpuStress();
        StopMemoryStress();
        StopStorageStress();
    }

    /// <summary>
    /// Coleta de telemetria do Modo Jogo: não executa nenhuma carga, apenas registra
    /// os snapshots enquanto a partida roda, até a duração escolhida (ou até parar manualmente).
    /// Ao final salva o relatório com o tempo realmente coletado.
    /// </summary>
    public async Task StartGameCollectionAsync(TimeSpan duration)
    {
        if (GameCollectionStatus == StressStatus.Running) return;

        _gameCollectionCancellation?.Dispose();
        _gameCollectionCancellation = CancellationTokenSource.CreateLinkedTokenSource(_cancellation.Token);
        var token = _gameCollectionCancellation.Token;
        GameCollectionStatus = StressStatus.Running;
        GameCollectionElapsed = TimeSpan.Zero;
        Status = "Coleta do Modo Jogo iniciada — nenhum teste de carga será executado.";
        _dataCollector.StartCollecting(ReportTestType.Game);

        var stopwatch = System.Diagnostics.Stopwatch.StartNew();
        var unlimited = duration == Timeout.InfiniteTimeSpan;
        var foregroundDurations = new Dictionary<string, double>(StringComparer.OrdinalIgnoreCase);
        var lastForegroundSample = TimeSpan.Zero;
        try
        {
            while (true)
            {
                await Task.Delay(500, token);
                var elapsed = stopwatch.Elapsed;
                GameCollectionElapsed = elapsed;
                if (elapsed - lastForegroundSample >= TimeSpan.FromSeconds(2))
                {
                    var delta = (elapsed - lastForegroundSample).TotalSeconds;
                    lastForegroundSample = elapsed;
                    var foreground = ForegroundWindowLabel();
                    if (foreground != null)
                        foregroundDurations[foreground] = foregroundDurations.TryGetValue(foreground, out var seconds) ? seconds + delta : delta;
                }
                if (!unlimited && elapsed >= duration) break;
            }
            GameCollectionStatus = StressStatus.Completed;
        }
        catch (OperationCanceledException)
        {
            GameCollectionStatus = StressStatus.Cancelled;
        }
        catch (Exception)
        {
            GameCollectionStatus = StressStatus.Failed;
        }
        finally
        {
            stopwatch.Stop();
            GameCollectionElapsed = stopwatch.Elapsed;
            var reportStatus = GameCollectionStatus switch
            {
                StressStatus.Completed => "Concluído",
                StressStatus.Cancelled => "Cancelado",
                _ => "Falha"
            };
            string? gameName = null;
            if (foregroundDurations.Count > 0)
                gameName = foregroundDurations.OrderByDescending(pair => pair.Value).First().Key;
            try
            {
                var id = await _dataCollector.SaveReportAsync(stopwatch.Elapsed, reportStatus, gameName);
                if (id > 0)
                {
                    Status = GameCollectionStatus == StressStatus.Cancelled
                        ? "Coleta do Modo Jogo cancelada — relatório salvo."
                        : GameCollectionStatus == StressStatus.Failed
                            ? "Falha na coleta do Modo Jogo — relatório salvo."
                            : "Coleta do Modo Jogo concluída — relatório salvo.";
                    await AutoSendReportToServer(id);
                }
                else
                {
                    Status = "Coleta do Modo Jogo sem dados suficientes — nenhum relatório salvo.";
                }
            }
            catch (Exception ex)
            {
                Status = $"Erro ao salvar a coleta do Modo Jogo: {ex.Message}";
            }
        }
    }

    public void StopGameCollection() => _gameCollectionCancellation?.Cancel();

    /// <summary>
    /// Rótulo da janela em primeiro plano — o título da janela (costuma ser o nome do jogo)
    /// ou o nome do processo — ignorando o próprio aplicativo e o explorer. Amostrado durante
    /// a coleta do Modo Jogo para identificar em qual jogo os dados foram coletados.
    /// </summary>
    private static string? ForegroundWindowLabel()
    {
        try
        {
            var hwnd = GetForegroundWindow();
            if (hwnd == IntPtr.Zero) return null;
            _ = GetWindowThreadProcessId(hwnd, out var processId);
            if (processId == 0) return null;
            using var process = System.Diagnostics.Process.GetProcessById((int)processId);
            if (process.ProcessName.Equals("EME.Diagnostics.App", StringComparison.OrdinalIgnoreCase) ||
                process.ProcessName.Equals("explorer", StringComparison.OrdinalIgnoreCase))
                return null;
            var title = process.MainWindowTitle?.Trim();
            return string.IsNullOrWhiteSpace(title) ? process.ProcessName : title;
        }
        catch
        {
            return null;
        }
    }

    [System.Runtime.InteropServices.LibraryImport("user32.dll")]
    private static partial IntPtr GetForegroundWindow();

    [System.Runtime.InteropServices.LibraryImport("user32.dll")]
    private static partial uint GetWindowThreadProcessId(IntPtr hWnd, out uint lpdwProcessId);

    public async Task LoadReportsAsync()
    {
        SavedReports = await _reportRepository.GetAllReportsAsync();
        OnPropertyChanged(nameof(SavedReports));
    }

    public async Task DeleteReportAsync(long id)
    {
        await _reportRepository.DeleteReportAsync(id);
        await LoadReportsAsync();
    }

    public async Task<StressReportDetail?> GetReportDetailAsync(long id)
    {
        return await _reportRepository.GetReportAsync(id);
    }

    public string? GetReceivedReportPdfPath(RemoteReportInfo report)
    {
        if (string.IsNullOrEmpty(report?.Id)) return null;
        var dir = _serverService.ReportsDirectory;
        var files = Directory.GetFiles(dir, $"{report.Id}_*.pdf");
        return files.FirstOrDefault();
    }

    public async Task<string?> ExportReceivedReportPdfAsync(RemoteReportInfo report)
    {
        var srcPath = GetReceivedReportPdfPath(report);
        if (srcPath == null) return null;

        var docs = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "EMEDiagnostics");
        Directory.CreateDirectory(docs);
        var destPath = Path.Combine(docs, $"Relatorio_{report.MachineName}_{report.TestType}_{report.Id}.pdf");
        if (!File.Exists(destPath))
            await Task.Run(() => File.Copy(srcPath, destPath, overwrite: false));
        return destPath;
    }

    public async Task<string?> ExportAndOpenReceivedReportPdfAsync(RemoteReportInfo report)
    {
        var path = await ExportReceivedReportPdfAsync(report);
        if (path is null) return null;
        System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo
        {
            FileName = path,
            UseShellExecute = true
        });
        return path;
    }

    public async Task<string> ExportReportPdfAsync(long id)
    {
        var docs = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "EMEDiagnostics");
        Directory.CreateDirectory(docs);
        var existingPath = Directory.EnumerateFiles(docs, $"Relatorio_{id}_*.pdf")
            .OrderByDescending(File.GetLastWriteTimeUtc)
            .FirstOrDefault();
        if (existingPath is not null)
            return existingPath;

        var path = Path.Combine(docs, $"Relatorio_{id}_{DateTime.Now:yyyy-MM-dd_HHmmss}.pdf");
        return await _reportService.ExportPdfAsync(id, path);
    }

    public async Task<string> ExportAndOpenReportPdfAsync(long id)
    {
        var path = await ExportReportPdfAsync(id);
        System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo
        {
            FileName = path,
            UseShellExecute = true
        });
        return path;
    }

    private static MEMORYSTATUSEX GetMemoryStatus()
    {
        var mem = new MEMORYSTATUSEX();
        mem.dwLength = (uint)System.Runtime.InteropServices.Marshal.SizeOf<MEMORYSTATUSEX>();
        GlobalMemoryStatusEx(ref mem);
        return mem;
    }

    private static int GetDefaultMemorySize()
    {
        var mem = GetMemoryStatus();
        return (int)Math.Clamp((long)(mem.ullAvailPhys / (1024 * 1024)), 64, 65536);
    }

    [System.Runtime.InteropServices.LibraryImport("kernel32.dll", SetLastError = true)]
    [return: System.Runtime.InteropServices.MarshalAs(System.Runtime.InteropServices.UnmanagedType.Bool)]
    private static partial bool GlobalMemoryStatusEx(ref MEMORYSTATUSEX lpBuffer);

    [System.Runtime.InteropServices.StructLayout(System.Runtime.InteropServices.LayoutKind.Sequential)]
    private struct MEMORYSTATUSEX
    {
        public uint dwLength;
        public uint dwMemoryLoad;
        public ulong ullTotalPhys;
        public ulong ullAvailPhys;
        public ulong ullTotalPageFile;
        public ulong ullAvailPageFile;
        public ulong ullTotalVirtual;
        public ulong ullAvailVirtual;
        public ulong ullAvailExtendedVirtual;
    }

    private void OnCpuStressMetricsUpdated(object? sender, CpuStressMetrics metrics) => CpuStressMetrics = metrics;
    private void OnGpuStressMetricsUpdated(object? sender, GpuStressMetrics metrics) => GpuStressMetrics = metrics;
    private void OnMemoryStressMetricsUpdated(object? sender, MemoryStressMetrics metrics) => MemoryStressMetrics = metrics;
    private void OnStorageStressMetricsUpdated(object? sender, StorageStressMetrics metrics) => StorageStressMetrics = metrics;
    private void OnVramTestMetricsUpdated(object? sender, VramTestMetrics metrics) => VramTestMetrics = metrics;

    private async Task RefreshLoopAsync(CancellationToken cancellationToken)
    {
        try
        {
            while (await _timer.WaitForNextTickAsync(cancellationToken))
            {
                await RefreshAsync();
                if (GpuStressStatus == StressStatus.Running && Snapshot.Gpu.Temperature is >= 90)
                    _gpuStressCancellation?.Cancel();
            }
        }
        catch (OperationCanceledException) { }
    }

    public void Dispose()
    {
        _cpuStressCancellation?.Cancel();
        _gpuStressCancellation?.Cancel();
        _memoryStressCancellation?.Cancel();
        _combinedStressCancellation?.Cancel();
        _gameCollectionCancellation?.Cancel();
        _storageStressCancellation?.Cancel();
        _vramTestCancellation?.Cancel();
        _cpuStressEngine.MetricsUpdated -= OnCpuStressMetricsUpdated;
        _gpuStressEngine.MetricsUpdated -= OnGpuStressMetricsUpdated;
        _memoryStressEngine.MetricsUpdated -= OnMemoryStressMetricsUpdated;
        _storageStressEngine.MetricsUpdated -= OnStorageStressMetricsUpdated;
        _vramTest.MetricsUpdated -= OnVramTestMetricsUpdated;
        _cancellation.Cancel();
        _serverService.Stop();
        _clientService.Stop();
        _timer.Dispose();
        _cpuStressCancellation?.Dispose();
        _gpuStressCancellation?.Dispose();
        _memoryStressCancellation?.Dispose();
        _storageStressCancellation?.Dispose();
        _vramTestCancellation?.Dispose();
        _combinedStressCancellation?.Dispose();
        _gameCollectionCancellation?.Dispose();
        _gpuStressEngine.DisposeAsync().AsTask().GetAwaiter().GetResult();
        _serverService.Dispose();
        _clientService.Dispose();
        _vramTest.Dispose();
        _cancellation.Dispose();
    }
}

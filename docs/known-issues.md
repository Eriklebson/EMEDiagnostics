# Problemas Conhecidos

## Leitura da fonte digital pode exigir o iCUE fechado

- O iCUE 5 **pode** segurar o dispositivo HID da Corsair HXi/RMi; quando isso acontece, o `CorsairPsuGroup` falha com `ProtocolError: Can't read vendor string` (comprovado em testes A/B na HX850i). Já foi observado funcionando com o iCUE aberto quando ele não estava consultando o dispositivo — por isso a leitura é tentada novamente a cada 30 s.
- O app não derruba a coleta por isso: o grupo é criado isolado, a falha vira status `iCUE ativo — feche o iCUE para ler a fonte` e a reconexão é tentada a cada 30 s. Fechar o iCUE faz a fonte aparecer sem reiniciar o app.
- Se o iCUE abrir **depois** que a fonte já foi conectada, as leituras podem ficar nulas (contenção do barramento); fechar o iCUE ou reiniciar o app restabelece.
- A HX850i não implementa o comando `IN_AMPS` (corrente de entrada): **watts da tomada e eficiência não são medidos** — são estimativas (≈) derivadas da potência de saída medida pela curva mínima 80+ Platinum, junto com o uso ≈ (saída ÷ capacidade nominal lida do nome da fonte).
- O SDK do iCUE não expõe sensores para aplicativos externos (apenas iluminação/controle), por isso não é usado como fonte de dados.

## Exportação de PDF bloqueada pelo Defender (Controlled Folder Access)

- O **Controlled Folder Access** do Microsoft Defender protege `Documents`, `Desktop` e `Pictures` e bloqueia a gravação de apps que não estão na lista de permitidos. Nesta máquina foi ativado em 08/12/2026.
- Sintoma: clicar em **PDF** na página Relatórios mostra `Erro ao exportar: Não foi possível localizar o arquivo '...\Relatorio_XX_....pdf'` na barra de status. A geração (QuestPDF) funciona; apenas a escrita no destino é negada. Relatórios antigos continuam abrindo porque reutilizam o arquivo já salvo.
- Diagnóstico: eventos **1123/1124** em `Microsoft-Windows-Windows Defender/Operational` (ex.: `... foi impedido de modificar %userprofile%\Documents\EMEDiagnostics\ pelo Acesso Controlado a Pastas`).
- Correção (sem desativar a proteção): registrar os executáveis do app como aplicativos permitidos:
  `Add-MpPreference -ControlledFolderAccessAllowedApplications "<caminho>\EME.Diagnostics.App.exe"` — cobrir o binário do atalho da Área de Trabalho (`src\...\bin\x64\Release\...`), `release\` e `C:\Program Files\EMEDiagnostics`.
- Verificar a lista com `(Get-MpPreference).ControlledFolderAccessAllowedApplications`.
- A permissão leva alguns segundos para propagar após o `Add-MpPreference`; aguardar antes de testar a gravação.
- Instalações em outras máquinas precisam da mesma permissão; considerar registrá-la no `installer.iss` (ainda não implementado).

## Inicialização da interface

- Evitar controles que dependam de recursos internos de tema quando houver alternativa desenhada pelo aplicativo. O `ProgressBar` do armazenamento tentou resolver `TabViewScrollButtonBackground` e encerrou o processo com `0xc000027b`; ele foi substituído por uma barra própria.
- Exceções fatais capturáveis da interface são registradas em `%LOCALAPPDATA%\EMEDiagnostics\ui_crash.log`.

## PawnIO Driver

- LHM 0.9.6+ requer PawnIO driver para acesso ring 0 (SMU/MSR)
- Sem PawnIO: Load e Voltagem funcionam, mas Temperatura/Potência/Clock retornam 0
- Instalado automaticamente pelo instalador Inno Setup via `PawnIO_setup.exe`
- Se não instalou → executar manualmente `C:\Program Files\EME Diagnostics\PawnIO_setup.exe`

## LHM DeviceRemoved

- GPU stress engine detecta `Win32Exception: "The device was removed"` (0x887A0005)
- Engine entra em estado remoção e para, sinalizando `GpuStressResult.Removed`
- UI mostra badge "Proteção térmica" se temperatura passou de 90°C

## GPU Engine Native DLL

- `EME.Diagnostics.GpuEngine.dll` é nativa C++, compilada para x64
- Requer `D3D11_1.h` e DirectX 11 Runtime redistribuível já presente no Windows 10+
- Se falhar carregar → engine não inicia

## Banco de Dados

- Seed contém ~25 mil CPUs (incluindo laptop)
- Database de 31MB inclusa no instalador
- Arquiteturas Intel: Raptor Lake, Alder Lake, Meteor Lake, Arrow Lake, Lunar Lake
- Arquiteturas AMD: Zen 1-5, Dragon Range, Phoenix

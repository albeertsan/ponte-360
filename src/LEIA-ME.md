# Ponte 360 · Versão 1.5

Aplicativo de área de trabalho em C# 5 e WPF para Windows 10/11 x64 com .NET Framework 4.8. O Ponte 360 converte comandos de controles HID em sinais de um Xbox 360 virtual. Consulte **Guia.txt** para calibrar o controle e configurar perfis.

## Compilar

Extraia a pasta, abra o PowerShell nela e execute o comando abaixo. O script usa o compilador da pasta Framework64 do Windows e gera `bin\Ponte 360.exe`. A compilação é offline e não instala software.

    .\Build.ps1

O `Build.ps1` verifica os hashes SHA-256 do cliente .NET e do instalador original do ViGEmBus antes de incorporá-los ao executável. O pacote inclui o tema `Theme.xaml` e as licenças dos dois componentes.

## Usar o Ponte 360

Conecte o controle por USB ou Bluetooth. O Ponte 360 detecta controles HID automaticamente, incluindo DualShock 4, DualSense e modelos compatíveis. Apenas um controle fica ativo por vez. Para trocar de dispositivo, abra **Mais opções**.

Se o controle já usa **XInput**, o Ponte 360 apenas exibe os comandos, sem criar uma cópia virtual. O indicador de bateria usa os dados disponíveis no controle ou no Windows. A leitura pode ser aproximada, por faixas ou indisponível.

Para controles HID, escolha **Controle › Ativar Xbox** antes de abrir o jogo. O Xbox virtual pode aguardar a conexão do controle físico. Se faltar o driver, use **Instalar driver e ativar Xbox**. O Ponte 360 verifica o SHA-256 do instalador oficial assinado, solicita autorização do Windows (UAC) e ativa o Xbox assim que detecta o driver instalado. Se o Windows pedir uma reinicialização, salve o trabalho e reinicie manualmente.

Em **Calibrar controle**, solte os analógicos para medir o centro e siga as etapas automáticas. Gire o esquerdo, depois o direito, e pressione os dois gatilhos ou escolha **Pular gatilhos**. Revise os resultados e clique em **Salvar calibração**. Cancelar preserva os ajustes anteriores.

Em **Mais opções › Mapeamento**, escolha **Automático**, **PlayStation**, **ABXY** ou **Android** e clique em **Aplicar**. Use **Ajustes finos** para ajustar a resposta ou restaurar os padrões. A calibração funciona sem o driver e sem elevação. O menu **•••** permite criar perfis, salvos por modelo em arquivos XML na pasta `%LOCALAPPDATA%\Ponte 360\Perfis`.

Na Steam, se o jogo registrar o mesmo comando duas vezes, selecione apenas o Xbox virtual no jogo. Se necessário, abra **Propriedades › Controle** na Biblioteca e desative a Entrada Steam para esse jogo.

O **X** envia o Ponte 360 para a bandeja do Windows e exibe uma notificação. Use o ícone perto do relógio ou execute `Ponte 360.exe` novamente para reabrir a janela. Para encerrar, clique com o botão direito no ícone e escolha a opção de sair.

Com o driver instalado, execute o comando abaixo no PowerShell para iniciar a emulação de um controle HID. O argumento `--xbox` não instala o driver.

    & ".\bin\Ponte 360.exe" --xbox

## Componentes

- Input.cs abre o dispositivo HID em modo compartilhado, lê os descritores e recebe os dados de forma assíncrona. SonyReports.cs interpreta os relatórios USB e Bluetooth de controles DualShock 4 e DualSense.
- NativePad.cs consulta os jogadores XInput, os comandos e a carga informada pelo dispositivo. Battery.cs consulta o nível de bateria que o Windows associa ao controle HID.
- Layouts.cs define os mapeamentos iniciais. Profile.cs cuida das associações, zonas mortas, curvas de resposta, inversões, centro e extremos dos eixos e persistência em XML.
- Bridge.cs faz a leitura em segundo plano, administra a reconexão e coloca o Xbox em repouso durante a calibração guiada ou na falta de entrada.
- Xbox.cs implementa o envio atômico de estado a um controle virtual do ViGEmBus e consulta os jogadores XInput.
- DriverSetup.cs valida o instalador incorporado, solicita elevação só para o instalador e aguarda a detecção do barramento.
- Wizard.cs orienta a captura de centro e limites. Tray.cs controla a notificação, o menu na bandeja e a restauração da janela.
- App.cs, Theme.xaml, Visual.cs, Monitor.cs, Mapping.cs e Calibration.cs implementam a interface.
- GamepadView.cs projeta as peças do controle em perspectiva. PadMotion.cs suaviza os movimentos de LB, RB, LT e RT apenas na tela. A atualização para quando as peças chegam à posição final ou a janela fica oculta.

## Testes

Encerre o Ponte 360 pela bandeja do Windows. Execute os blocos abaixo na mesma sessão do PowerShell, na pasta extraída. O teste de interface cria imagens de diagnóstico e o ícone.

    .\Build.ps1 -Test
    .\bin\Check.exe
    $fx = "$env:windir\Microsoft.NET\Framework64\v4.0.30319"
    $entrada = @('Input.cs', 'SonyReports.cs', 'NativePad.cs', 'Battery.cs')
    $perfis = $entrada + @('Profile.cs', 'Layouts.cs')
    & "$fx\csc.exe" /nologo /platform:x64 /codepage:65001 /out:bin\ProfileTest.exe @perfis ProfileTest.cs
    .\bin\ProfileTest.exe
    & "$fx\csc.exe" /nologo /platform:x64 /codepage:65001 /out:bin\LayoutTest.exe @perfis LayoutTest.cs
    .\bin\LayoutTest.exe
    & "$fx\csc.exe" /nologo /platform:x64 /codepage:65001 /out:bin\PadMotionTest.exe @perfis PadMotion.cs PadMotionTest.cs
    .\bin\PadMotionTest.exe

Os testes Sony e XInput usam relatórios simulados. O teste de bateria verifica os dados de carga e, se encontrar controles HID, consulta os dispositivos físicos.

    & "$fx\csc.exe" /nologo /platform:x64 /codepage:65001 /out:bin\SonyReportsTest.exe @entrada SonyReportsTest.cs
    .\bin\SonyReportsTest.exe
    & "$fx\csc.exe" /nologo /platform:x64 /codepage:65001 /out:bin\NativePadTest.exe @entrada NativePadTest.cs
    .\bin\NativePadTest.exe
    & "$fx\csc.exe" /nologo /platform:x64 /codepage:65001 /out:bin\BatteryTest.exe @entrada BatteryTest.cs
    .\bin\BatteryTest.exe

Para gerar a prévia animada com comandos simulados, execute o script abaixo. Ele gera preview.gif sem acionar o Xbox virtual.

    .\Preview.ps1

O primeiro diagnóstico registra as capacidades e a carga do controle ativo, sem gerar comandos. A chamada `Check.exe hid` aguarda a conexão e registra os limites dos eixos observados sem salvar o perfil.

    .\bin\Check.exe probe
    .\bin\Check.exe hid

Diagnóstico de XInput. O código de saída 2 significa que o barramento está ausente. O argumento opcional --test só deve ser usado com o driver já presente e os jogos fechados. Ele cria um controle temporário, confirma pequenas variações nos eixos e gatilhos e remove o controle.

    $lib = 'lib\netstandard2.0'
    & "$fx\csc.exe" /nologo /platform:x64 /codepage:65001 "/reference:$fx\netstandard.dll" "/reference:$lib\Nefarius.ViGEm.Client.dll" "/out:$lib\XboxTest.exe" Xbox.cs XboxTest.cs
    .\lib\netstandard2.0\XboxTest.exe

## Dependências

- Nefarius.ViGEm.Client 1.21.256. A DLL foi extraída do pacote NuGet oficial, identificado em `Nefarius.ViGEm.Client.nuspec`. Licença MIT em `ViGEm.NET.LICENSE.txt`.
- ViGEmBus 1.22.0. A pasta contém `ViGEmBus_1.22.0_x64_x86_arm64.exe` e a licença BSD de três cláusulas em `ViGEmBus.LICENSE.txt`. O SHA-256 do instalador oficial é `89220A7865076B342892F98865F3499FB7C4CFD673159E89D352C360FD014C6A`.

O projeto ViGEmBus foi arquivado em 2023, após a versão 1.22.0. Para remover o driver do sistema, procure **Nefarius Virtual Gamepad Emulation Bus Driver** em **Aplicativos instalados** do Windows e selecione **Desinstalar**.

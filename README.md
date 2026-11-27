# NX-PLEX

Plug-in de efeito VST3 em C++ com JUCE 8.0.12. Aceita áudio mono e estéreo e oferece ganho automatizável de −60 a +12 dB. O ganho começa em 0 dB e é salvo com a sessão da DAW.

## Compilar no Windows x64

Instale Git, CMake 3.22 ou superior e Visual Studio 2022 (ou Build Tools) com a carga de trabalho **Desenvolvimento para desktop com C++**, incluindo MSVC e Windows SDK. A primeira configuração requer acesso ao GitHub para baixar o JUCE.

Extraia o ZIP, abra o PowerShell na pasta que contém este README e execute:

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File .\build-windows.ps1
```

O plug-in fica em `build-win\NXPLEX_artefacts\Release\VST3\NX-PLEX.vst3`. Copie a pasta `NX-PLEX.vst3` inteira para `C:\Program Files\Common Files\VST3`. Na DAW de 64 bits, atualize a lista de plug-ins, insira o NX-PLEX em uma faixa de áudio e mova o controle de ganho. Salve e reabra a sessão para verificar a restauração do parâmetro.

O workflow **Windows VST3** também gera o bundle x64 como artefato do GitHub Actions.

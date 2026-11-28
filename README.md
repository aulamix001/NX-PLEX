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

## Aplicativo Windows x64

Baixe o artefato **NX-PLEX-App-Windows-x64** do workflow, extraia o ZIP inteiro e execute `NX-PLEX.exe`. Mantenha a pasta `NX-PLEX.vst3` ao lado do aplicativo. A aba lateral **Plug-in** permite arrastar o pacote para destinos que aceitam arquivos VST3. A aba **Instalação** copia o pacote para a pasta VST3 do usuário. Atualize a lista de plug-ins na DAW e arraste o efeito do navegador de plug-ins da DAW para a faixa.

### Inserir o efeito na pista selecionada no REAPER

1. Instale o VST3 pela aba **Instalação**. Se o plug-in não aparecer no REAPER, confira o diretório na configuração de VST e execute a nova varredura.
2. No REAPER, abra **Actions → Show action list → New action → Load ReaScript**, carregue `NX-PLEX-Bridge.lua` do ZIP e execute a ação. Mantenha a ação em execução enquanto usar o app.
3. Selecione uma única pista de áudio no REAPER. No aplicativo, clique em **NX-PLEX — Adicionar FX**. O indicador FX confirma a inserção na cadeia da pista.

### Biblioteca REA

Com a ponte do REAPER ativa, a aba lateral **REA** lista os plug-ins reconhecidos pelo host, incluindo JSFX, efeitos nativos e plug-ins externos. Busque pelo nome ou formato, selecione uma pista e clique em um item. O REAPER insere o efeito e abre sua janela.

Para associar uma imagem real a um efeito, clique com o botão direito no item da biblioteca **REA**, escolha **Associar imagem…** e selecione uma captura PNG ou JPG. A miniatura fica salva no perfil do Windows.

A biblioteca abre ao iniciar. As abas laterais mostram a coleção, efeitos, instrumentos, MIDI FX e favoritos. Use a busca e os filtros de formato e categoria para encontrar um item. As categorias são sugeridas pelo nome que o REAPER fornece. O menu de contexto permite guardar um favorito ou associar uma captura da interface do plug-in. Os itens sem captura mostram o formato. Para ver o nome da pista selecionada, execute a versão do script incluída no mesmo ZIP que o aplicativo.

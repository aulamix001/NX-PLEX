# NX-PLEX

Aplicativo Windows x64 para buscar os efeitos e instrumentos reconhecidos pelo REAPER e inseri-los na pista selecionada.

## Usar com o REAPER

1. No GitHub Actions, abra o workflow **Windows App** e baixe **NX-PLEX-App-Windows-x64**. Extraia o ZIP inteiro e execute `NX-PLEX.exe`.
2. No REAPER, abra **Actions → Show action list → New action → Load ReaScript**. Escolha `NX-PLEX-Bridge.lua` na pasta extraída, selecione a ação e clique em **Run**. Mantenha-a em execução enquanto usa o aplicativo.
3. Selecione uma pista. Na **Biblioteca REA**, encontre o plug-in e clique no item. Pelo teclado, selecione com as setas e pressione Enter. O REAPER insere o plug-in na cadeia de efeitos e abre a janela dele. O indicador **FX** confirma o resultado.

A biblioteca oferece filtros por formato e categorias sugeridas pelo nome do efeito. Clique com o botão direito em um item para salvá-lo nos **Favoritos** ou associar uma captura PNG ou JPG. Os itens sem captura mostram o formato. As imagens e os favoritos ficam no perfil do usuário do Windows.

## Compilar o aplicativo

Com o SDK do .NET 8, execute na raiz do projeto:

```powershell
dotnet publish Launcher/NX-PLEX.Launcher.csproj -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -o build-app
Copy-Item -LiteralPath Reaper/NX-PLEX-Bridge.lua -Destination build-app
```

Execute `build-app\NX-PLEX.exe`. O pacote já inclui o runtime do .NET.

Use o seletor no cartão quando o REAPER reconhecer variantes de canais, como **Stereo** ou **Mono → Stereo**. O menu abre a variante selecionada uma vez. O clique no corpo do cartão abre a variante padrão. A aba **FX Chains** usa as cadeias locais encontradas pelo script da ponte.

Em **Ajustes**, é possível guardar as preferências de janela e aparência, consultar os atalhos e ver a saúde da biblioteca.

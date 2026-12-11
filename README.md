# Buscador de Drivers

Aplicativo para Windows que **verifica os drivers instalados no PC e mostra quais podem ser atualizados**, com a opção de baixar a nova versão direto para a pasta Downloads.

É um executável único e portátil: roda em qualquer Windows 10/11 64 bits, sem instalar nada e sem precisar de permissão de administrador.

![Tela do Buscador de Drivers](docs/screenshot.png)

## Funcionalidades

- **Varredura completa** de todos os drivers dos dispositivos conectados (vídeo, áudio, rede, chipset, USB, armazenamento etc.).
- **Quatro fontes de atualização:**
  - **Windows Update:** drivers que a Microsoft oferece para o seu hardware.
  - **Catálogo do Microsoft Update:** versões mais novas para drivers antigos que o Windows Update não oferece.
  - **Site da NVIDIA:** versão mais recente do driver Game Ready para a sua placa GeForce.
  - **Site da AMD:** versão mais recente do AMD Software (Adrenalin) para placas Radeon.
- **Alerta de driver antigo:** drivers de terceiros com mais de 3 anos são destacados, mesmo sem atualização conhecida.
- **Download com um clique** para a pasta Downloads, com barra de progresso e opção de cancelar.
- **Filtros e pesquisa** por status, nome, categoria ou fornecedor.
- **Relatório em CSV** para abrir no Excel.
- **Só avisa, nunca instala nada sozinho:** você decide o que instalar.

## Como usar

1. Baixe o `BuscadorDrivers.exe` na página de [Releases](../../releases) do repositório.
2. Abra o arquivo e clique em **Escanear agora**. A varredura leva cerca de um minuto.
3. Selecione um driver com **Atualização disponível** e clique em **Baixar driver**.
4. Instale o arquivo baixado:
   - **`.exe`** (NVIDIA e AMD): execute o instalador.
   - **`.cab`** (Windows Update e Catálogo da Microsoft): extraia o arquivo e, no Gerenciador de Dispositivos, clique com o botão direito no dispositivo, depois em **Atualizar driver > Procurar no computador**, e escolha a pasta extraída.

> **Dica:** antes de atualizar drivers de chipset ou de armazenamento, crie um ponto de restauração do Windows.

> **Aviso do SmartScreen:** como o executável não tem assinatura digital, o Windows pode mostrar "O Windows protegeu o computador". Clique em **Mais informações** e depois em **Executar assim mesmo**.

## Como compilar a partir do código

### Requisitos

- Windows 10 ou 11 (64 bits)
- [.NET SDK 10](https://dotnet.microsoft.com/download) ou mais recente

### Rodar em modo de desenvolvimento

```powershell
git clone https://github.com/SEU-USUARIO/SEU-REPOSITORIO.git
cd SEU-REPOSITORIO
dotnet run --project BuscadorDrivers
```

Também é possível abrir o arquivo `BuscadorDrivers.slnx` no Visual Studio 2022 (17.13 ou mais recente) ou no Rider e apertar **F5**.

### Gerar o executável único

```powershell
dotnet publish BuscadorDrivers -c Release -o publish
```

O arquivo `publish\BuscadorDrivers.exe` (cerca de 50 MB) já inclui o .NET e pode ser copiado para qualquer PC, inclusive por pendrive.

### Modo linha de comando

O executável também faz a varredura sem abrir a janela e salva o resultado em CSV:

```powershell
.\BuscadorDrivers.exe --relatorio relatorio.csv
```

## Como funciona

| Etapa | O que faz | Arquivo |
|---|---|---|
| 1. Inventário | Lê os drivers instalados e os IDs de hardware via WMI (`Win32_PnPSignedDriver`, `Win32_PnPEntity`) | `DriverInventory.cs` |
| 2. Windows Update | Pergunta à Windows Update Agent API quais drivers estão disponíveis para este PC | `WindowsUpdateChecker.cs` |
| 3. Fabricantes | Consulta NVIDIA e AMD pela versão mais recente do driver de vídeo | `VendorChecker.cs` |
| 4. Catálogo | Procura versões mais novas dos drivers antigos no Catálogo do Microsoft Update | `CatalogClient.cs` |
| 5. Análise | Cruza tudo e classifica cada driver (atualização disponível, antigo, em dia, desconectado) | `DriverAnalyzer.cs` |
| 6. Download | Gera um link atualizado e baixa o arquivo para a pasta Downloads | `DriverDownloader.cs` |

Interface (WinForms): `MainForm.cs` e `Ui.cs`.

## Privacidade

O programa não coleta nem envia dados pessoais. Para consultar as atualizações, ele envia apenas:

- à **Microsoft**, os IDs de hardware dos dispositivos (o mesmo que o Windows Update já faz);
- à **NVIDIA**, o modelo da placa de vídeo;
- à **AMD**, nada além do acesso à página pública de downloads.

## Limitações

- **Intel:** o site da Intel bloqueia consultas automáticas, então os drivers Intel são verificados pelo Windows Update e pelo Catálogo da Microsoft.
- **AMD:** placas antigas (RX 400/500, Vega) usam um ramo de drivers de manutenção; confirme no site da AMD antes de instalar.
- **Drivers antigos:** muitos fabricantes param de lançar drivers para hardware antigo. Nesses casos, o driver marcado como "antigo" já é a versão final.

## Tecnologias

- C# / .NET 10
- Windows Forms
- WMI (`System.Management`)
- Windows Update Agent API (COM)

# Solo el usuario de Windows que instaló las cuentas puede abrir estos archivos.
param(
    [Parameter(Mandatory)]
    [ValidateSet('mostrador','flota','auditoria')]
    [string]$Perfil
)
$ErrorActionPreference = 'Stop'
$usuario = 'andisa_' + $Perfil.ToLowerInvariant()
$ruta = Join-Path $env:LOCALAPPDATA "ANDISA\MSSQLLocalDB\$usuario.xml"
$credencial = Import-Clixml -LiteralPath $ruta
if ($credencial.UserName -ne $usuario) { throw 'La credencial no corresponde a la cuenta.' }

# Evitar que la clave pase al historial o la sincronización del portapapeles.
Add-Type -AssemblyName System.Windows.Forms
$datos = [System.Windows.Forms.DataObject]::new()
$datos.SetText($credencial.GetNetworkCredential().Password)
$datos.SetData('CanIncludeInClipboardHistory', [IO.MemoryStream]::new([byte[]]@(0,0,0,0)))
$datos.SetData('CanUploadToCloudClipboard', [IO.MemoryStream]::new([byte[]]@(0,0,0,0)))
[System.Windows.Forms.Clipboard]::SetDataObject($datos, $true)
Write-Output "Usuario: $usuario. Pega la clave en los próximos 30 segundos."
try {
    Start-Sleep -Seconds 30
} finally {
    if ([System.Windows.Forms.Clipboard]::GetText() -ceq $datos.GetText()) {
        [System.Windows.Forms.Clipboard]::Clear()
    }
}

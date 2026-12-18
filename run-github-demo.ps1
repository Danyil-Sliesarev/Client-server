[CmdletBinding()]
param([switch]$Configure)

$ErrorActionPreference = 'Stop'
Set-Location -LiteralPath $PSScriptRoot
$settingsPath = Join-Path $PSScriptRoot 'runtime/github-oauth.xml'
if ($Configure -or -not (Test-Path -LiteralPath $settingsPath)) {
    Add-Type -AssemblyName System.Windows.Forms
    Add-Type -AssemblyName System.Drawing
    $form = New-Object System.Windows.Forms.Form
    $form.Text = 'GitHub OAuth - Obrii Booking'
    $form.ClientSize = New-Object System.Drawing.Size(560,230)
    $form.StartPosition = 'CenterScreen'
    $form.TopMost = $true
    $label = New-Object System.Windows.Forms.Label
    $label.Text = 'Paste Client ID and Client Secret from your GitHub OAuth App.'
    $label.SetBounds(18,16,520,30)
    $form.Controls.Add($label)
    $idLabel = New-Object System.Windows.Forms.Label
    $idLabel.Text = 'Client ID'
    $idLabel.SetBounds(18,53,520,20)
    $form.Controls.Add($idLabel)
    $idBox = New-Object System.Windows.Forms.TextBox
    $idBox.SetBounds(18,76,520,24)
    $form.Controls.Add($idBox)
    $secretLabel = New-Object System.Windows.Forms.Label
    $secretLabel.Text = 'Client Secret'
    $secretLabel.SetBounds(18,111,520,20)
    $form.Controls.Add($secretLabel)
    $secretBox = New-Object System.Windows.Forms.TextBox
    $secretBox.UseSystemPasswordChar = $true
    $secretBox.SetBounds(18,133,520,24)
    $form.Controls.Add($secretBox)
    $button = New-Object System.Windows.Forms.Button
    $button.Text = 'Save and start'
    $button.SetBounds(18,177,150,32)
    $button.Add_Click({
        if ([string]::IsNullOrWhiteSpace($idBox.Text) -or [string]::IsNullOrWhiteSpace($secretBox.Text)) {
            [System.Windows.Forms.MessageBox]::Show('Both fields are required.') | Out-Null
            return
        }
        $form.DialogResult = [System.Windows.Forms.DialogResult]::OK
        $form.Close()
    })
    $form.Controls.Add($button)
    $form.AcceptButton = $button
    if ($form.ShowDialog() -ne [System.Windows.Forms.DialogResult]::OK) { exit 1 }
    New-Item -ItemType Directory -Force -Path (Split-Path $settingsPath) | Out-Null
    $credential = New-Object System.Management.Automation.PSCredential($idBox.Text.Trim(), (ConvertTo-SecureString $secretBox.Text.Trim() -AsPlainText -Force))
    $credential | Export-Clixml -LiteralPath $settingsPath
    $form.Dispose()
}
$credential = Import-Clixml -LiteralPath $settingsPath
$env:GitHub__ClientId = $credential.UserName
$env:GitHub__ClientSecret = $credential.GetNetworkCredential().Password
Remove-Item Env:GitHub__DevelopmentBaseUrl -ErrorAction SilentlyContinue
$env:ASPNETCORE_ENVIRONMENT = 'Development'
$env:Auth__SigningKey = [Convert]::ToBase64String([Security.Cryptography.RandomNumberGenerator]::GetBytes(48))
$env:Demo__Enabled = 'true'
$env:ConnectionStrings__Booking = 'Data Source=runtime/github-demo.db'
$env:Storage__Path = 'runtime/github-demo-photos'
$env:Storage__AzureContainer = ''
dotnet run --no-launch-profile --urls 'https://localhost:7443'
exit $LASTEXITCODE

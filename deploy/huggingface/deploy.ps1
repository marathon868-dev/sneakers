param(
    [Parameter(Mandatory = $true)][string]$Token,
    [string]$SpaceName = "sneakerlab"
)

$ErrorActionPreference = "Stop"
$api = "https://huggingface.co/api"
$headers = @{ Authorization = "Bearer $Token" }

Write-Host "1/4 Проверяю токен..."
$who = Invoke-RestMethod -Uri "$api/whoami-v2" -Headers $headers
$user = $who.name
Write-Host "    Пользователь: $user"

Write-Host "2/4 Создаю Space $user/$SpaceName..."
$body = @{ name = $SpaceName; type = "space"; sdk = "docker"; private = $false } | ConvertTo-Json
try {
    Invoke-RestMethod -Method Post -Uri "$api/repos/create" -Headers $headers `
        -ContentType "application/json" -Body $body | Out-Null
    Write-Host "    Space создан"
}
catch {
    if ($_.Exception.Response.StatusCode.value__ -eq 409) {
        Write-Host "    Space уже существует, обновляю файлы"
    }
    else { throw }
}

Write-Host "3/4 Пушу Dockerfile и README..."
$root = Split-Path -Parent $PSScriptRoot
$tmp = Join-Path ([System.IO.Path]::GetTempPath()) "hf-space-$SpaceName"
if (Test-Path $tmp) { Remove-Item $tmp -Recurse -Force }
New-Item -ItemType Directory -Path $tmp | Out-Null
Copy-Item (Join-Path $PSScriptRoot "Dockerfile") $tmp
Copy-Item (Join-Path $PSScriptRoot "README.md") $tmp
Push-Location $tmp
try {
    git init -b main | Out-Null
    git add . | Out-Null
    git -c user.name="SneakerLab" -c user.email="deploy@example.com" commit -m "SneakerLab demo" | Out-Null
    $remote = "https://${user}:$Token@huggingface.co/spaces/$user/$SpaceName"
    git push --force $remote main 2>&1 | Select-Object -Last 3
}
finally { Pop-Location }

$url = "https://$($user.ToLower() -replace '_','-')-$SpaceName.hf.space"
Write-Host "4/4 Жду сборку (обычно 5-10 минут): $url"
for ($i = 1; $i -le 60; $i++) {
    Start-Sleep -Seconds 20
    try {
        $rt = Invoke-RestMethod -Uri "$api/spaces/$user/$SpaceName/runtime" -Headers $headers
        Write-Host "    [$i] stage=$($rt.stage)"
        if ($rt.stage -eq "RUNNING") {
            $domain = $rt.domains | Where-Object { $_.stage -eq "READY" } | Select-Object -First 1
            if ($domain) { Write-Host "Готово: https://$($domain.domain)" }
            else { Write-Host "Готово: $url" }
            break
        }
        if ($rt.stage -eq "BUILD_ERROR" -or $rt.stage -eq "RUNTIME_ERROR") {
            Write-Host "Ошибка сборки. Логи: https://huggingface.co/spaces/$user/$SpaceName"
            break
        }
    }
    catch { Write-Host "    [$i] статус пока недоступен" }
}
& {
    $ErrorActionPreference = 'Stop'
    $ProgressPreference = 'SilentlyContinue'

    $machine = Get-ItemProperty 'HKLM:\SYSTEM\CurrentControlSet\Control\Session Manager\Environment'
    $name = switch ($machine.PROCESSOR_ARCHITECTURE) {
        'AMD64' { 'ians-forth-win-x64' }
        'ARM64' { 'ians-forth-win-arm64' }
        'x86' { 'ians-forth-win-x86' }
        default { throw "Ian's Forth has no build for $_ processors" }
    }

    $releases = 'https://github.com/IanWold/Forth/releases'
    $url = if ($env:IANS_FORTH_VERSION) {
        "$releases/download/$env:IANS_FORTH_VERSION/$name.zip"
    } else {
        "$releases/latest/download/$name.zip"
    }

    $dir = if ($env:IANS_FORTH_INSTALL_DIR) { $env:IANS_FORTH_INSTALL_DIR } else { "$env:LOCALAPPDATA\Programs\ians-forth" }
    $dir = (New-Item $dir -ItemType Directory -Force).FullName

    $temp = Join-Path ([IO.Path]::GetTempPath()) "ians-forth-$([guid]::NewGuid())"
    New-Item $temp -ItemType Directory | Out-Null

    try {
        Write-Host "Downloading $url"
        Invoke-WebRequest $url -OutFile "$temp\ians-forth.zip" -UseBasicParsing
        Expand-Archive "$temp\ians-forth.zip" $temp

        Move-Item "$temp\$name\ians-forth.exe" "$dir\ians-forth.exe" -Force
        Write-Host "Installed $dir\ians-forth.exe"
    } finally {
        Remove-Item $temp -Recurse -Force
    }

    $path = (Get-Item 'HKCU:\Environment').GetValue('Path', '', 'DoNotExpandEnvironmentNames')
    $entries = @($path -split ';' | Where-Object { $_ })

    if ($entries -notcontains $dir) {
        Set-ItemProperty 'HKCU:\Environment' Path (($entries + $dir) -join ';') -Type ExpandString

        [Environment]::SetEnvironmentVariable('IANS_FORTH_PATH_CHANGED', '1', 'User')
        [Environment]::SetEnvironmentVariable('IANS_FORTH_PATH_CHANGED', [NullString]::Value, 'User')

        Write-Host "Added $dir to your PATH"
    }

    if (($env:Path -split ';') -notcontains $dir) {
        $env:Path += ";$dir"
    }

    Write-Host 'To start it, run: ians-forth'
}

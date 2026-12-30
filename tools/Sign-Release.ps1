# PowerShell 7 on the release owner's Windows PC
param(
    [Parameter(Mandatory)][version]$Version,
    [Parameter(Mandatory)][string]$Archive,
    [Parameter(Mandatory)][string]$Output
)
$ErrorActionPreference='Stop'
$key=[Security.Cryptography.CngKey]::Open('Blank_link Release Signing v1')
$signer=[Security.Cryptography.ECDsaCng]::new($key)
try {
    if([Convert]::ToBase64String($signer.ExportSubjectPublicKeyInfo()) -cne 'MFkwEwYHKoZIzj0CAQYIKoZIzj0DAQcDQgAEPka+CsUK7NfYxHGTsLPyk7CpkALeiINomBOGdy/iBiXIfliI/gHjn0L4EgM6OOzBWM7vNLJvYHgFpfHHBdZqoA=='){throw 'Unexpected signing key'}
    if($Version.Revision -ne -1 -or $Version.Build -lt 0){throw 'Use major.minor.patch'}
    $path=(Resolve-Path -LiteralPath $Archive).Path
    $zipHash=(Get-FileHash -LiteralPath $path -Algorithm SHA256).Hash
    $zip=[IO.Compression.ZipFile]::OpenRead($path)
    try{
        $stream=$zip.GetEntry('Blank_link/Blank_link.exe').Open()
        try{$exeHash=[Convert]::ToHexString([Security.Cryptography.SHA256]::HashData($stream))}finally{$stream.Dispose()}
    }finally{$zip.Dispose()}
    $tag=$Version.ToString(3)
    $payload=[Text.Encoding]::ASCII.GetBytes("Blank_link update v1`n$tag`n$zipHash`n$exeHash")
    $signature=$signer.SignData($payload,[Security.Cryptography.HashAlgorithmName]::SHA256,[Security.Cryptography.DSASignatureFormat]::IeeeP1363FixedFieldConcatenation)
    [ordered]@{Version=$tag; ZipHash=$zipHash; ExeHash=$exeHash; Signature=[Convert]::ToBase64String($signature)} | ConvertTo-Json | Set-Content -LiteralPath $Output -Encoding utf8NoBOM
}finally{$signer.Dispose();$key.Dispose();}

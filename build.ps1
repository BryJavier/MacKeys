# Builds MacKeys.exe with the C# compiler that ships with Windows.
$csc = "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
& $csc /nologo /target:winexe /out:"$PSScriptRoot\MacKeys.exe" `
    /r:System.Windows.Forms.dll /r:System.Drawing.dll `
    "$PSScriptRoot\Engine.cs" "$PSScriptRoot\Program.cs" "$PSScriptRoot\Chooser.cs"
exit $LASTEXITCODE

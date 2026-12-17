# English Speech Sampler

Windows Speech API（SAPI）を使って、英文を読み上げるデスクトップアプリです。講義スライドや教材に使う音声を試聴し、WAVとして保存できます。

## 動作環境

- 64ビット版Windowsと .NET Framework 4.x
- Windows SAPIから利用できる英語音声。Microsoft Zira Desktop（米国英語）で動作確認済みです。

## 使い方

1. `EnglishSpeechSampler.exe` を起動し、読み上げたい英文を入力します。
2. 英語音声、読み上げ速度、音量を選びます。速度は `0` が標準で、負の値で遅く、正の値で速くなります。
3. **試聴**で読み上げ、**停止**で中断できます。
4. **WAVに保存**を押し、保存先を指定します。出力はPCM 44.1 kHz、16 bit、モノラルです。

音声一覧には、このPCでSAPIから利用できる英語音声が表示されます。一覧が空の場合は、Windowsの音声設定で英語の音声パッケージを確認してください。

## ソースからビルド

`EnglishSpeechSampler.cs` のあるフォルダでPowerShellを開き、Windowsの .NET Frameworkに付属する `csc.exe` でビルドします。

```powershell
$csc = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
& $csc /nologo /target:winexe /platform:x64 /optimize+ /codepage:65001 `
    /reference:System.Windows.Forms.dll,System.Drawing.dll,Microsoft.CSharp.dll `
    /out:EnglishSpeechSampler.exe EnglishSpeechSampler.cs
if ($LASTEXITCODE -ne 0) { throw 'ビルドに失敗しました。' }
```

ビルド後、`./EnglishSpeechSampler.exe` を実行します。画面にはWindows Forms、音声合成にはSAPIの `SpVoice` を使っています。

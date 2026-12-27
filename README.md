# Windows Speech Sampler

Windows Speech API（SAPI）を使う読み上げアプリです。PC にインストールされている SAPI 音声を選び、読み上げを試聴したり WAV に保存したりできます。

## 動作環境

- 64 ビット版 Windows と .NET Framework 4.x
- 64 ビットの Windows SAPI から利用できる音声

## 使い方

1. `WindowsSpeechSampler.exe` を起動し、**音声**の一覧から使いたい音声を選びます。
2. 選んだ音声の言語でテキストを入力し、読み上げ速度と音量を調整します。速度は `0` が標準で、負の値で遅く、正の値で速くなります。
3. **試聴**で読み上げ、**停止**で中断できます。
4. **WAVに保存**を押し、保存先を指定します。出力はPCM 44.1 kHz、16 bit、モノラルです。


起動時に、この PC の 64 ビット SAPI が認識する音声をすべて読み込みます。言語情報を取得できる音声には、名前の末尾に言語・地域タグを表示します。確認した音声は Microsoft Zira Desktop（米国英語、`en-US`）、Microsoft Haruka
Desktop（日本語、`ja-JP`）、Microsoft Huihui
Desktop（簡体字中国語・中国大陸、`zh-CN`）です。

## Windows 11 で音声パッケージを追加する

1. **設定 → 時刻と言語 → 音声認識**を開きます。`Win + R` で `ms-settings:speech` を実行しても開けます。
2. **音声の管理 → 音声を追加**を選び、必要な言語と地域を検索します。簡体字中国語なら `中文` を検索し、\*\*簡体中国語（中国大陸）\*\*を選びます。
3. **追加**を押してインストールを待ちます。**インストールされている音声パッケージ**に言語が表示されることを確認します。表示が更新されないときは、設定アプリを開き直します。
4. Speech Sampler を起動し直し、新しい音声が一覧に表示されることを確認します。


このアプリの一覧には、追加した音声のうち 64 ビット SAPI に登録された音声が表示されます。ナレーター専用の自然な音声（Microsoft Xiaoxiao (Natural) など）は、ナレーターの設定で選択できます。[Microsoft の対応言語と音声の案内](https://support.microsoft.com/ja-jp/accessibility/windows/narrator/appendix-a-supported-languages-and-voices)

## ソースからビルド

`WindowsSpeechSampler.cs` のあるフォルダでPowerShellを開き、Windowsの .NET Frameworkに付属する `csc.exe` でビルドします。

```powershell
$csc = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'  
& $csc /nologo /target:winexe /platform:x64 /optimize+ /codepage:65001 `  
    /reference:System.Windows.Forms.dll,System.Drawing.dll,Microsoft.CSharp.dll `  
    /out:WindowsSpeechSampler.exe WindowsSpeechSampler.cs  
if ($LASTEXITCODE -ne 0) { throw 'ビルドに失敗しました。' }
```

ビルド後、`./WindowsSpeechSampler.exe` を実行します。画面にはWindows Forms、音声合成にはSAPIの `SpVoice` を使っています。

 

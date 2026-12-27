using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;

namespace EnglishSpeechSampler
{
    internal static class Program
    {
        [STAThread]
        private static void Main()
        {
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            using (var form = new SpeechForm())
                Application.Run(form);
        }
    }

    internal sealed class VoiceChoice
    {
        public readonly string Id;
        private readonly string name;

        public VoiceChoice(string id, string name)
        {
            Id = id;
            this.name = name;
        }

        public override string ToString() { return name; }
    }

    internal static class Sapi
    {
        private const int SpeakAsync = 1;
        private const int PurgeBeforeSpeak = 2;
        private const int SpeakPlainText = 16;
        private const int CreateWaveStream = 3;
        private const int Pcm44100Hz16BitMono = 34;

        public static List<VoiceChoice> InstalledVoices()
        {
            var result = new List<VoiceChoice>();
            dynamic voice = Create("SpVoice");
            dynamic tokens = null;
            try
            {
                tokens = voice.GetVoices("", "");
                int count = tokens.Count;
                for (int index = 0; index < count; index++)
                {
                    dynamic token = tokens.Item(index);
                    try
                    {
                        result.Add(new VoiceChoice((string)token.Id, DescribeVoice((object)token)));
                    }
                    catch (COMException)
                    {
                        // An incomplete registration may lack a usable token ID or description.
                    }
                    finally { Release(token); }
                }
            }
            finally
            {
                Release(tokens);
                Release(voice);
            }
            return result;
        }

        private static string DescribeVoice(dynamic token)
        {
            string name = token.GetDescription(0);
            string languages;
            try { languages = token.GetAttribute("Language"); }
            catch (COMException) { return name; }
            if (string.IsNullOrEmpty(languages))
                return name;

            var tags = new List<string>();
            foreach (string value in languages.Split(';'))
            {
                int id;
                if (!int.TryParse(value, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out id))
                    continue;
                try
                {
                    string tag = CultureInfo.GetCultureInfo(id).Name;
                    if (tag.Length > 0 && !tags.Contains(tag))
                        tags.Add(tag);
                }
                catch (CultureNotFoundException)
                {
                    // The voice remains selectable even if a language tag is unavailable.
                }
            }
            return tags.Count > 0 ? name + " [" + string.Join(", ", tags) + "]" : name;
        }

        public static object CreateVoice(VoiceChoice selection, int rate, int volume)
        {
            dynamic voice = Create("SpVoice");
            dynamic token = null;
            try
            {
                token = Create("SpObjectToken");
                token.SetId(selection.Id, "", false);
                voice.Voice = token;
                voice.Rate = rate;
                voice.Volume = volume;
                return voice;
            }
            catch
            {
                Release(voice);
                throw;
            }
            finally { Release(token); }
        }

        public static void Play(dynamic voice, string text)
        {
            voice.Speak(text, SpeakAsync | SpeakPlainText);
        }

        public static bool IsDone(dynamic voice)
        {
            if (!(bool)voice.WaitUntilDone(0))
                return false;
            dynamic status = voice.Status;
            try
            {
                Marshal.ThrowExceptionForHR((int)status.LastHResult);
                return true;
            }
            finally { Release(status); }
        }

        public static void Stop(dynamic voice)
        {
            voice.Speak("", SpeakAsync | PurgeBeforeSpeak | SpeakPlainText);
        }

        public static void SaveWave(string destination, bool overwrite, VoiceChoice selection,
            int rate, int volume, string text)
        {
            string temporary = Path.Combine(Path.GetDirectoryName(destination),
                ".speech-tts-" + Guid.NewGuid().ToString("N") + ".wav");
            try
            {
                SynthesizeWave(temporary, selection, rate, volume, text);
                if (overwrite)
                    File.Replace(temporary, destination, null);
                else
                    File.Move(temporary, destination);
            }
            finally
            {
                if (File.Exists(temporary))
                    File.Delete(temporary);
            }
        }

        private static void SynthesizeWave(string path, VoiceChoice selection, int rate,
            int volume, string text)
        {
            dynamic voice = CreateVoice(selection, rate, volume);
            dynamic stream = null;
            dynamic format = null;
            try
            {
                stream = Create("SpFileStream");
                format = stream.Format;
                format.Type = Pcm44100Hz16BitMono;
                stream.Format = format;
                stream.Open(path, CreateWaveStream, false);
                try
                {
                    voice.AllowAudioOutputFormatChangesOnNextSet = false;
                    voice.AudioOutputStream = stream;
                    voice.Speak(text, SpeakPlainText);
                }
                finally { stream.Close(); }
            }
            finally
            {
                Release(voice);
                Release(format);
                Release(stream);
            }
        }

        private static object Create(string name)
        {
            return Activator.CreateInstance(Type.GetTypeFromProgID("SAPI." + name, true));
        }

        public static void Release(object instance)
        {
            if (instance != null)
                Marshal.ReleaseComObject(instance);
        }
    }

    internal sealed class SpeechForm : Form
    {
        private static readonly Color Ink = Color.FromArgb(23, 44, 56);
        private static readonly Color Accent = Color.FromArgb(0, 98, 86);
        private readonly ComboBox voices = new ComboBox();
        private readonly NumericUpDown rate = new NumericUpDown();
        private readonly NumericUpDown volume = new NumericUpDown();
        private readonly TextBox script = new TextBox();
        private readonly Button play = new Button();
        private readonly Button stop = new Button();
        private readonly Button save = new Button();
        private readonly Label status = new Label();
        private readonly System.Windows.Forms.Timer timer = new System.Windows.Forms.Timer();
        private object preview;
        private bool saving;

        public SpeechForm()
        {
            Text = "音声サンプル";
            Font = new Font("Yu Gothic UI", 10.5f);
            ForeColor = Ink;
            BackColor = Color.FromArgb(246, 249, 248);
            AutoScaleMode = AutoScaleMode.Dpi;
            StartPosition = FormStartPosition.CenterScreen;
            ClientSize = new Size(850, 530);
            MinimumSize = new Size(640, 440);

            var layout = new TableLayoutPanel();
            layout.Dock = DockStyle.Fill;
            layout.Padding = new Padding(24, 16, 24, 12);
            layout.ColumnCount = 1;
            layout.RowCount = 6;
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 54));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 68));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 30));
            layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 63));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 28));
            Controls.Add(layout);

            var heading = new Label();
            heading.Text = Text;
            heading.Font = new Font(Font.FontFamily, 20, FontStyle.Bold);
            heading.TextAlign = ContentAlignment.MiddleLeft;
            heading.Dock = DockStyle.Fill;
            heading.UseMnemonic = false;
            layout.Controls.Add(heading, 0, 0);

            var settings = new TableLayoutPanel();
            settings.Dock = DockStyle.Fill;
            settings.Margin = Padding.Empty;
            settings.ColumnCount = 3;
            settings.RowCount = 1;
            settings.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            settings.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 108));
            settings.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 92));
            layout.Controls.Add(settings, 0, 1);

            voices.DropDownStyle = ComboBoxStyle.DropDownList;
            voices.DropDownWidth = 480;
            rate.Minimum = -10;
            rate.Maximum = 10;
            volume.Minimum = 0;
            volume.Maximum = 100;
            volume.Value = 100;
            settings.Controls.Add(Field("音声", voices), 0, 0);
            settings.Controls.Add(Field("読み上げ速度", rate), 1, 0);
            settings.Controls.Add(Field("音量 (%)", volume), 2, 0);

            var scriptLabel = new Label();
            scriptLabel.Text = "読み上げるテキスト";
            scriptLabel.AutoSize = true;
            scriptLabel.Anchor = AnchorStyles.Left;
            layout.Controls.Add(scriptLabel, 0, 2);
            script.Multiline = true;
            script.AcceptsReturn = true;
            script.ScrollBars = ScrollBars.Vertical;
            script.Dock = DockStyle.Fill;
            script.Font = new Font("Segoe UI", 13);
            script.Text = "Automatic speech recognition converts spoken language into text.";
            layout.Controls.Add(script, 0, 3);

            var buttons = new FlowLayoutPanel();
            buttons.FlowDirection = FlowDirection.RightToLeft;
            buttons.Dock = DockStyle.Fill;
            buttons.WrapContents = false;
            buttons.Padding = new Padding(0, 10, 0, 0);
            StyleButton(save, "WAVに保存", 144, true);
            StyleButton(stop, "停止", 82, false);
            StyleButton(play, "試聴", 96, false);
            buttons.Controls.AddRange(new Control[] { save, stop, play });
            layout.Controls.Add(buttons, 0, 4);

            status.Dock = DockStyle.Fill;
            status.AutoEllipsis = true;
            status.TextAlign = ContentAlignment.MiddleLeft;
            status.UseMnemonic = false;
            status.ForeColor = Color.FromArgb(70, 90, 99);
            layout.Controls.Add(status, 0, 5);

            play.Click += delegate { StartPreview(); };
            stop.Click += delegate { StopPreview(); };
            save.Click += delegate { StartSave(); };
            script.TextChanged += delegate { UpdateButtons(); };
            voices.SelectedIndexChanged += delegate { UpdateButtons(); };
            timer.Interval = 125;
            timer.Tick += delegate { CheckPreview(); };
            LoadVoices();
            ActiveControl = script;
            script.SelectAll();
        }

        private static Control Field(string caption, Control control)
        {
            var field = new TableLayoutPanel();
            field.Dock = DockStyle.Fill;
            field.Margin = new Padding(3, 2, 8, 0);
            field.ColumnCount = 1;
            field.RowCount = 2;
            field.RowStyles.Add(new RowStyle(SizeType.Absolute, 24));
            field.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            var label = new Label();
            label.Text = caption;
            label.AutoSize = true;
            label.Anchor = AnchorStyles.Left;
            control.Dock = DockStyle.Top;
            field.Controls.Add(label, 0, 0);
            field.Controls.Add(control, 0, 1);
            return field;
        }

        private static void StyleButton(Button button, string text, int width, bool primary)
        {
            button.Text = text;
            button.Size = new Size(width, 39);
            button.Margin = new Padding(7, 0, 0, 0);
            if (primary)
            {
                button.FlatStyle = FlatStyle.Flat;
                button.FlatAppearance.BorderSize = 0;
                button.BackColor = Accent;
                button.ForeColor = Color.White;
            }
        }

        private void LoadVoices()
        {
            try
            {
                foreach (VoiceChoice choice in Sapi.InstalledVoices())
                    voices.Items.Add(choice);
                if (voices.Items.Count > 0)
                {
                    voices.SelectedIndex = 0;
                    status.Text = "WAV  •  44.1 kHz / 16 bit / モノラル";
                }
                else
                {
                    status.Text = "SAPI音声が見つかりません。Windowsの音声設定を確認してください。";
                }
            }
            catch (Exception error) { ShowError("Windows SAPIを初期化できませんでした。", error); }
            UpdateButtons();
        }

        private void UpdateButtons()
        {
            bool ready = !saving && preview == null;
            bool canSpeak = ready && voices.SelectedItem != null && !string.IsNullOrWhiteSpace(script.Text);
            play.Enabled = canSpeak;
            save.Enabled = canSpeak;
            stop.Enabled = preview != null;
            voices.Enabled = ready && voices.Items.Count > 0;
            rate.Enabled = ready && voices.Items.Count > 0;
            volume.Enabled = ready && voices.Items.Count > 0;
        }

        private void StartPreview()
        {
            try
            {
                preview = Sapi.CreateVoice((VoiceChoice)voices.SelectedItem, (int)rate.Value, (int)volume.Value);
                Sapi.Play(preview, script.Text);
                status.Text = "読み上げ中…";
                timer.Start();
                UpdateButtons();
            }
            catch (Exception error)
            {
                FinishPreview();
                ShowError("読み上げを開始できませんでした。", error);
            }
        }

        private void CheckPreview()
        {
            try
            {
                if (!Sapi.IsDone(preview))
                    return;
                FinishPreview();
                status.Text = "読み上げが完了しました。";
            }
            catch (Exception error)
            {
                FinishPreview();
                ShowError("読み上げ中にエラーが発生しました。", error);
            }
        }

        private void StopPreview()
        {
            if (preview == null)
                return;
            try
            {
                Sapi.Stop(preview);
                status.Text = "読み上げを停止しました。";
            }
            catch (Exception error) { ShowError("読み上げを停止できませんでした。", error); }
            finally { FinishPreview(); }
        }

        private void FinishPreview()
        {
            timer.Stop();
            Sapi.Release(preview);
            preview = null;
            UpdateButtons();
        }

        private void StartSave()
        {
            using (var dialog = new SaveFileDialog())
            {
                dialog.Title = "音声をWAVとして保存";
                dialog.Filter = "WAV 音声 (*.wav)|*.wav";
                dialog.DefaultExt = "wav";
                dialog.FileName = "speech-sample.wav";
                dialog.RestoreDirectory = true;
                if (dialog.ShowDialog(this) == DialogResult.OK)
                    BeginWaveExport(dialog.FileName, File.Exists(dialog.FileName));
            }
        }

        private void BeginWaveExport(string destination, bool overwrite)
        {
            var selection = (VoiceChoice)voices.SelectedItem;
            int currentRate = (int)rate.Value;
            int currentVolume = (int)volume.Value;
            string text = script.Text;
            saving = true;
            status.Text = "WAVを書き出しています…";
            UpdateButtons();
            var worker = new Thread(delegate()
            {
                Exception failure = null;
                try { Sapi.SaveWave(destination, overwrite, selection, currentRate, currentVolume, text); }
                catch (Exception error) { failure = error; }
                BeginInvoke((Action)delegate
                {
                    saving = false;
                    UpdateButtons();
                    if (failure == null)
                        status.Text = "保存しました  " + Path.GetFileName(destination);
                    else
                        ShowError("WAVを保存できませんでした。", failure);
                });
            });
            worker.SetApartmentState(ApartmentState.STA);
            worker.Start();
        }

        private void ShowError(string message, Exception error)
        {
            status.Text = message;
            MessageBox.Show(this, message + Environment.NewLine + error.Message, Text,
                MessageBoxButtons.OK, MessageBoxIcon.Error);
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            if (saving && e.CloseReason == CloseReason.UserClosing)
            {
                e.Cancel = true;
                return;
            }
            StopPreview();
            base.OnFormClosing(e);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                timer.Dispose();
                Sapi.Release(preview);
                preview = null;
            }
            base.Dispose(disposing);
        }
    }
}

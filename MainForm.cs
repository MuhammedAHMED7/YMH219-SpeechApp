namespace SpeechApp;

public sealed class MainForm : Form
{
    readonly ComboBox languages=new(){DropDownStyle=ComboBoxStyle.DropDownList,Width=110},
        voices=new(){DropDownStyle=ComboBoxStyle.DropDownList,Width=235};
    readonly RichTextBox editor=new(){Dock=DockStyle.Fill, BorderStyle=BorderStyle.None,Font=new Font("Segoe UI",15)};
    readonly ComboBox inputs = new() { DropDownStyle = ComboBoxStyle.DropDownList, Width = 194, AccessibleName = "Mikrofon girişi" };
    readonly ProgressBar level = new() { Width = 100, Height = 20, Margin = new Padding(5,7,4,0), AccessibleName = "Giriş seviyesi" };
    readonly Label levelText = StudioUi.Tag("Beklemede");
    readonly Button unmute;
    readonly Label status=StudioUi.Status();
    readonly Button read,mic,wav,stop,clear;
    CancellationTokenSource? active;
    bool closing;
    string Lang=>languages.SelectedIndex==0?"tr":"en";
    public MainForm()
    {
        StudioUi.Window(this,"Fırat Speech  /  Ses atölyesi");
        var choices=StudioUi.Bar();
        languages.Items.AddRange(["Türkçe","English"]);
        choices.Controls.AddRange([StudioUi.Tag("Dil"),languages,StudioUi.Tag("Okuma sesi"),voices]);
        read=StudioUi.Button("Sesli oku",async (_,_)=>await Read());
        mic=StudioUi.Button("Mikrofonu başlat",async (_,_)=>await Listen());
        wav=StudioUi.Button("WAV çözümle",async (_,_)=>await OpenWave());
        stop=StudioUi.Button("Durdur",(_,_)=>active?.Cancel());stop.Enabled=false;
        clear=StudioUi.Button("Temizle",(_,_)=>editor.Clear());
        var capture = StudioUi.Bar();
        capture.AutoScroll = false;
        capture.AutoSize = true;
        capture.AutoSizeMode = AutoSizeMode.GrowAndShrink;
        capture.MinimumSize = new Size(0, 55);
        inputs.DropDownWidth = 340;
        unmute = StudioUi.Button("Sessizi aç", (_, _) =>
        {
            try { Dictation.UnmuteDefaultInput(); ShowInputState(); }
            catch (Exception ex) { status.Text = "Sessiz durumu değiştirilemedi  ·  " + ex.Message; }
        });
        inputs.SelectedIndexChanged += (_, _) => ShowInputState();
        Activated += (_, _) => { if (active == null) ShowInputState(); };
        capture.Controls.AddRange([StudioUi.Tag("Mikrofon"), inputs, StudioUi.Tag("Giriş seviyesi"), level, levelText, unmute]);
        inputs.DropDown += (_, _) => RefreshInputs();
        RefreshInputs();
        var actions=StudioUi.Bar();actions.Controls.AddRange([read,mic,wav,stop,clear]);
        var pad=new Panel{Dock=DockStyle.Fill,Padding=new Padding(22),BackColor=Color.White};
        var caption=new Label{Text="METİN   /   DİKTE SONUCU",Dock=DockStyle.Top,Height=32,ForeColor=StudioUi.Accent};
        pad.Controls.Add(editor);pad.Controls.Add(caption);
        Controls.AddRange([pad,actions,capture,choices,StudioUi.Header("Fırat Speech"),status]);
        languages.SelectedIndexChanged+=(_,_)=>LoadVoices();languages.SelectedIndex=0;
        FormClosing+=(_,e)=>{if(active!=null){e.Cancel=true;closing=true;active.Cancel();}};
    }
    void ShowInputState()
    {
        var state = inputs.SelectedItem is MicrophoneChoice { Number: -1 }
            ? Dictation.DefaultInputState() : null;
        unmute.Visible = state?.Muted == true;
        levelText.Text = state?.Muted == true ? "Windows’ta sessiz" : "Beklemede";
    }

    void RefreshInputs()
    {
        var previous = inputs.SelectedItem as MicrophoneChoice;
        inputs.BeginUpdate();
        try
        {
            inputs.Items.Clear();
            inputs.Items.AddRange(Dictation.Inputs().ToArray());
            inputs.SelectedIndex = Math.Max(0, inputs.Items.IndexOf(previous ?? new(-1, "")));
        }
        catch (Exception ex) { status.Text = "Mikrofonlar listelenemedi  ·  " + ex.Message; }
        finally { inputs.EndUpdate(); }
    }
    void LoadVoices()
    {
        voices.Items.Clear();
        try {foreach(var v in VoiceStudio.Voices(Lang))voices.Items.Add(v);}
        catch(Exception ex){status.Text="Ses listesi alınamadı  ·  "+ex.Message;read.Enabled=false;return;}
        if(voices.Items.Count>0)voices.SelectedIndex=0;
        read.Enabled=voices.Items.Count>0;
        status.Text=read.Enabled?"Hazır  ·  Metin girin veya mikrofonu başlatın.":"Bu dil için okuma sesi eksik. README’deki ses kurulumunu uygulayın.";
    }
    async Task Run(string label,Func<CancellationToken,Task<string>> work)
    {
        if(active!=null)return;
        using var operation=active=new CancellationTokenSource();
        languages.Enabled=voices.Enabled=read.Enabled=clear.Enabled=mic.Enabled=wav.Enabled=false;
        inputs.Enabled=false; stop.Enabled=true;status.Text=label;
        try {var result=await work(operation.Token);status.Text=operation.IsCancellationRequested?"Durduruldu.":result;}
        catch(OperationCanceledException){status.Text="Durduruldu.";}
        catch(Exception ex){status.Text="İşlem tamamlanamadı  ·  "+ex.Message;}
        finally
        {
            inputs.Enabled=true; active=null;stop.Enabled=false;read.Enabled=voices.Items.Count>0;
            languages.Enabled=voices.Enabled=clear.Enabled=mic.Enabled=wav.Enabled=true;
            if(closing)BeginInvoke(Close);
        }
    }
    async Task Read()
    {
        if(string.IsNullOrWhiteSpace(editor.Text)){status.Text="Okunacak metni girin.";return;}
        if(voices.SelectedItem is not VoiceChoice v)return;
        await Run("Sesli okuma sürüyor…",async ct=>{await VoiceStudio.Speak(editor.Text,Lang,v,ct);return "Sesli okuma tamamlandı.";});
    }
    void AddWords(string words){if(words.Length>0)editor.AppendText((editor.TextLength>0?" ":"")+words);}
    async Task Listen()
    {
        if (inputs.SelectedItem is not MicrophoneChoice selected)
        {
            status.Text = "Bir mikrofon bağlayıp giriş listesini açın.";
            return;
        }
        ShowInputState();
        if (unmute.Visible)
        {
            status.Text = "Windows varsayılan mikrofonu sessizde. Sessizini açın veya başka bir giriş seçin.";
            return;
        }
        int peak = 0;
        var lang = Lang;
        var progress = new Progress<string>(AddWords);
        var levels = new Progress<int>(value =>
        {
            peak = Math.Max(peak, value);
            level.Value = value;
            levelText.Text = value > 5 ? "Sinyal var" : "Sessiz";
        });
        int initialLength = editor.TextLength;
        level.Value = 0;
        levelText.Text = "Hazırlanıyor";
        await Run("Mikrofon ve dil modeli hazırlanıyor…",async ct=>{
            await Task.Run(()=>Dictation.FromMicrophone(lang,progress,()=>BeginInvoke(()=>status.Text="●  Mikrofon dinleniyor"),ct,selected.Number,levels));
            return "Mikrofon kapatıldı.";
        });
        level.Value = 0;
        levelText.Text = "Beklemede";
        if (status.Text == "Durduruldu.")
        {
            status.Text = editor.TextLength > initialLength ? "Dikte metne eklendi."
                : peak <= 5 ? "Giriş çok düşük. Mikrofon seçimini, sessiz düğmesini ve Windows giriş düzeyini kontrol edin."
                : "Ses alındı, sözcük çözülemedi. Dili kontrol edip kısa bir cümleyle tekrar deneyin.";
        }
    }
    async Task OpenWave()
    {
        using var dialog=new OpenFileDialog{Filter="WAV ses dosyası|*.wav"};
        if(dialog.ShowDialog(this)==DialogResult.OK)await Transcribe(dialog.FileName);
    }
    internal async Task Transcribe(string path)
    {
        var lang=Lang;
        await Run("WAV dosyası çözümleniyor…",async ct=>{
            var text=await Task.Run(()=>Dictation.FromWave(path,lang,ct));
            AddWords(text);return text.Length>0?"WAV çözümlemesi tamamlandı.":"Dosyada anlaşılır konuşma bulunamadı.";
        });
    }
}
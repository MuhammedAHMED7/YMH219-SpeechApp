using System.Diagnostics;
using System.Speech.Synthesis;
using System.Text.Json;
using System.Threading.Channels;
using NAudio.Wave;
using Vosk;

namespace SpeechApp;

public sealed record VoiceChoice(string Name, bool External)
{
    public override string ToString()=>Name;
}

public static class VoiceStudio
{
    public static readonly string Data = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"YMH219","Speech");
    static string? Espeak()
    {
        var system=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),"eSpeak NG","espeak-ng.exe");
        if(File.Exists(system))return system;
        var local=Path.Combine(Data,"espeak");
        return Directory.Exists(local)?Directory.EnumerateFiles(local,"espeak-ng.exe",SearchOption.AllDirectories).FirstOrDefault():null;
    }
    public static List<VoiceChoice> Voices(string language)
    {
        var list=new List<VoiceChoice>();
        using var synth=new SpeechSynthesizer();
        foreach(var v in synth.GetInstalledVoices().Where(v=>v.Enabled && v.VoiceInfo.Culture.TwoLetterISOLanguageName==language))
            list.Add(new(v.VoiceInfo.Name,false));
        if(Espeak()!=null)list.Add(new($"eSpeak NG · {language}",true));
        return list;
    }
    public static async Task Synthesize(string text,string language,VoiceChoice voice,string wav,CancellationToken ct)
    {
        if(voice.External)
        {
            var info=new ProcessStartInfo(Espeak() ?? throw new FileNotFoundException("eSpeak NG bulunamadı.")){
                UseShellExecute=false,CreateNoWindow=true,RedirectStandardInput=true,StandardInputEncoding=new System.Text.UTF8Encoding(false)};
            foreach(var arg in new[]{"--path="+Path.GetDirectoryName(info.FileName),"-v",language,"-s","145","-b","1","-w",wav,"--stdin"})info.ArgumentList.Add(arg);
            using var process=Process.Start(info) ?? throw new IOException("Ses motoru başlatılamadı.");
            using var registration=ct.Register(()=>{try {if(!process.HasExited)process.Kill();}catch(InvalidOperationException){}});
            await process.StandardInput.WriteAsync(text);
            process.StandardInput.Close();
            await process.WaitForExitAsync(ct);
            if(process.ExitCode!=0)throw new IOException("eSpeak NG ses üretemedi.");
        }
        else
        {
            await Task.Run(()=>{
                using var synth=new SpeechSynthesizer();
                synth.SelectVoice(voice.Name);synth.SetOutputToWaveFile(wav);
                using var reg=ct.Register(synth.SpeakAsyncCancelAll);
                ct.ThrowIfCancellationRequested(); synth.Speak(text);
            },ct);
        }
        ct.ThrowIfCancellationRequested();
    }
    public static async Task Speak(string text,string lang,VoiceChoice voice,CancellationToken ct)
    {
        var path=Path.Combine(Path.GetTempPath(),Guid.NewGuid()+".wav");
        try
        {
            await Synthesize(text,lang,voice,path,ct);
            using var player=new System.Media.SoundPlayer(path);
            player.Load();
            using var registration=ct.Register(player.Stop);
            await Task.Run(()=>{ct.ThrowIfCancellationRequested();player.PlaySync();},ct);
        }
        finally {if(File.Exists(path))File.Delete(path);}
    }
}

public sealed record MicrophoneChoice(int Number, string Name)
{
    public override string ToString() => Name;
}

public static class Dictation
{
    public static (bool Muted, int Gain)? DefaultInputState()
    {
        try
        {
            using var devices = new NAudio.CoreAudioApi.MMDeviceEnumerator();
            using var input = devices.GetDefaultAudioEndpoint(NAudio.CoreAudioApi.DataFlow.Capture, NAudio.CoreAudioApi.Role.Multimedia);
            var volume = input.AudioEndpointVolume;
            return (volume.Mute, (int)Math.Round(100 * volume.MasterVolumeLevelScalar));
        }
        catch (System.Runtime.InteropServices.COMException) { return null; }
    }

    public static void UnmuteDefaultInput()
    {
        using var devices = new NAudio.CoreAudioApi.MMDeviceEnumerator();
        using var input = devices.GetDefaultAudioEndpoint(NAudio.CoreAudioApi.DataFlow.Capture, NAudio.CoreAudioApi.Role.Multimedia);
        input.AudioEndpointVolume.Mute = false;
    }

    public static List<MicrophoneChoice> Inputs()
    {
        var devices = new List<MicrophoneChoice> { new(-1, "Windows varsayılan girişi") };
        for (int i = 0; i < WaveInEvent.DeviceCount; i++)
            devices.Add(new(i, WaveInEvent.GetCapabilities(i).ProductName));
        return devices;
    }

    public static string ModelFolder(string language)=>Path.Combine(VoiceStudio.Data,"models",
        language=="tr"?"vosk-model-small-tr-0.3":"vosk-model-small-en-us-0.15");
    static Model OpenModel(string language)
    {
        var folder=ModelFolder(language);
        if(!Directory.Exists(folder))throw new DirectoryNotFoundException("Dil modeli eksik. README’deki modeli şu klasöre açın: "+folder);
        return new Model(folder);
    }
    static string Result(string json)
    {
        using var doc=JsonDocument.Parse(json);
        return doc.RootElement.GetProperty("text").GetString()??"";
    }
    public static string FromWave(string path,string language,CancellationToken ct)
    {
        using var model=OpenModel(language);
        using var recognizer=new VoskRecognizer(model,16000);
        using var input=new WaveFileReader(path);
        using var pcm=new MediaFoundationResampler(input,new WaveFormat(16000,16,1));
        var parts=new List<string>();var buffer=new byte[8000];
        int read;
        while((read=pcm.Read(buffer,0,buffer.Length))>0)
        {
            ct.ThrowIfCancellationRequested();
            if(recognizer.AcceptWaveform(buffer,read))parts.Add(Result(recognizer.Result()));
        }
        parts.Add(Result(recognizer.FinalResult()));
        return string.Join(" ",parts.Where(s=>s.Length>0));
    }
    // Maps -60..0 dBFS to the display range. Samples are signed little-endian PCM16.
    public static int InputLevel(ReadOnlySpan<byte> pcm)
    {
        int peak = 0;
        for (int i = 0; i + 1 < pcm.Length; i += 2)
        {
            int sample = System.Buffers.Binary.BinaryPrimitives.ReadInt16LittleEndian(pcm.Slice(i, 2));
            peak = Math.Max(peak, Math.Abs(sample));
        }
        if (peak == 0) return 0;
        double decibels = 20 * Math.Log10(peak / 32768d);
        return (int)Math.Clamp(Math.Round((decibels + 60) / 60 * 100), 0, 100);
    }

    public static async Task FromMicrophone(string language,IProgress<string> words,Action ready,CancellationToken ct, int deviceNumber = -1, IProgress<int>? levels = null)
    {
        if(WaveInEvent.DeviceCount==0)throw new InvalidOperationException("Mikrofon bulunamadı. Windows ses girişini ve mikrofon iznini kontrol edin.");
        using var model=OpenModel(language);
        using var recognizer=new VoskRecognizer(model,16000);
        using var mic=new WaveInEvent{DeviceNumber=deviceNumber,WaveFormat=new WaveFormat(16000,16,1),BufferMilliseconds=100};
        var queue=Channel.CreateBounded<byte[]>(60);
        mic.DataAvailable+=(_,e)=>{if(!queue.Writer.TryWrite(e.Buffer[..e.BytesRecorded]))queue.Writer.TryComplete(new IOException("Mikrofon verisi zamanında işlenemedi."));};
        mic.RecordingStopped+=(_,e)=>queue.Writer.TryComplete(e.Exception);
        ct.ThrowIfCancellationRequested();mic.StartRecording();
        using var reg=ct.Register(mic.StopRecording);ready();
        await foreach(var chunk in queue.Reader.ReadAllAsync())
        {
            levels?.Report(InputLevel(chunk));
            if(recognizer.AcceptWaveform(chunk,chunk.Length))words.Report(Result(recognizer.Result()));
        }
        words.Report(Result(recognizer.FinalResult()));
    }
}
namespace SpeechApp;

public sealed class MainForm : Form
{
    public MainForm()
    {
        Text = "SpeechApp";
        Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
    }
}

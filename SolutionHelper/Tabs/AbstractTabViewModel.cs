using ICSharpCode.AvalonEdit;
using SolutionHelper.Infrastructure;
using System.Diagnostics;
using System.Windows.Threading;

namespace SolutionHelper.Tabs;

public abstract class AbstractTabViewModel : AbstractNotifier
{
    private TextEditor? _textEditor;
    private string? _last;
    private readonly Stopwatch _logStopwatch = Stopwatch.StartNew();

    public Dispatcher Dispatcher { get; private set; } = Dispatcher.CurrentDispatcher;

    public abstract string Title { get; }


    public TextEditor? TextEditor
    {
        get => _textEditor;
        set
        {
            if (Equals(value, _textEditor)) return;
            _textEditor = value;
            if (_textEditor != null)
            {
                _textEditor.Text = _last;
            }
        }
    }


    protected void UpdateProgress(string message)
    {
        if (_logStopwatch.Elapsed.Milliseconds > 100)
        {
            _logStopwatch.Restart();
            Report(message);
        }
    }

    protected void Report(string message)
    {
        _last = message;
        Dispatcher.BeginInvoke(() =>
        {
            if (_textEditor != null) TextEditor.Text = message;
        }, DispatcherPriority.Render);
    }

    public virtual void OnClose()
    {
    }
}
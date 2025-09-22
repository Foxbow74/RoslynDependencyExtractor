using System.Diagnostics;
using System.Windows;
using System.Windows.Documents;
using System.Windows.Media;
using System.Windows.Threading;

namespace SolutionHelper;

public class MyTraceListener : TraceListener
{
    private readonly Section _section;
    private Paragraph _paragraph;

    private Dispatcher _dispatcher;

    public MyTraceListener(FlowDocument flowDocument)
    {
        _dispatcher = Dispatcher.CurrentDispatcher;
        Name = "Trace";
        _section = new Section { Margin = new Thickness(0), Padding = new Thickness(0) };
        _paragraph = AddText("Запуск");
        flowDocument.Blocks.Add(_section);
    }

    public override void Write(string message)
    {

        if (_section.Dispatcher.Thread.ManagedThreadId == Thread.CurrentThread.ManagedThreadId)
        {

            AddText(message);
        }
        else
        {
            _dispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle, new Action(() => AddText(message)));
        }

    }

    private Paragraph AddText(string message)
    {
        if (_paragraph == null || _paragraph.Inlines.Count > 250)
        {
            _paragraph = new Paragraph
            {
                FontSize = 10,
                FontFamily = new FontFamily("Tahoma"),
                Margin = new Thickness(0),
            };

            var first = _section.Blocks.FirstBlock;
            if (first == null)
            {
                _section.Blocks.Add(_paragraph);
            }
            else
            {
                _section.Blocks.InsertBefore(first, _paragraph);
            }
        }

        var fInline = _paragraph.Inlines.FirstInline;

        var timeRun = new Run(Now.ToShortTimeString() + "\t")
        {
            Foreground = Brushes.Gray,
        };

        // ReSharper disable once ConditionIsAlwaysTrueOrFalse
        if (fInline == null)
        {
            _paragraph.Inlines.Add(timeRun);
        }
        else
        {
            _paragraph.Inlines.InsertBefore(fInline, timeRun);
        }

        _paragraph.Inlines.InsertAfter(timeRun, new Run(message)
        {
            Foreground = GetForeground(message),
        });


        return _paragraph;
    }

    private Brush GetForeground(string message)
    {
        if (message.EndsWith(" пройден\r\n")) return Brushes.DarkGreen;
        if (message.EndsWith(" с ошибкой\r\n")) return Brushes.DarkRed;
        return Brushes.Black;
    }

    public override void WriteLine(string message)
    {
        Write(message + Environment.NewLine);
    }

    public void Clear()
    {
        _section.Blocks.Clear();
        _paragraph = null;

    }

    private static DateTime? _now;

    public DateTime Now => _now ?? DateTime.Now;

    //public class SetNow : IDisposable
    //{
    //    public SetNow(DateTime now)
    //    {
    //        _now = now;
    //    }


    //    public void Dispose()
    //    {
    //        _now = null;
    //    }
    //}
}
using System.Collections.Specialized;
using System.Windows;
using System.Windows.Controls;

namespace RSBot.Log.Views.Modern;

public partial class LogPage : UserControl
{
    public LogPage()
    {
        InitializeComponent();
        var viewModel = new LogPageViewModel();
        DataContext = viewModel;
        viewModel.Entries.CollectionChanged += OnEntriesChanged;
    }

    private void OnEntriesChanged(object sender, NotifyCollectionChangedEventArgs e)
    {
        if (e.Action != NotifyCollectionChangedAction.Add)
            return;

        LogList.ScrollIntoView(((LogPageViewModel)DataContext).Entries[^1]);
    }
}

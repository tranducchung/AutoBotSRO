using System.Linq;
using System.Windows.Controls;
using RSBot.Core;
using RSBot.Core.Client;

namespace RSBot.Shell;

public partial class ShellWindow
{
    private DivisionInfo _divisionInfo;
    private bool _loadingConnectionSelection;

    private void OnLoadDivisionInfo(DivisionInfo info)
    {
        Dispatch(() =>
        {
            _divisionInfo = info;
            PopulateConnectionSelection();
        });
    }

    private void PopulateConnectionSelection()
    {
        if (_divisionInfo == null || _divisionInfo.Divisions.Count == 0)
            return;

        _loadingConnectionSelection = true;
        try
        {
            DivisionBox.ItemsSource = _divisionInfo.Divisions.Select(division => division.Name).ToList();
            var divisionIndex = ClampIndex(
                GlobalConfig.Profile.DivisionIndex,
                _divisionInfo.Divisions.Count
            );
            DivisionBox.SelectedIndex = divisionIndex;
            PopulateServers(divisionIndex);
        }
        finally
        {
            _loadingConnectionSelection = false;
        }
    }

    private void PopulateServers(int divisionIndex)
    {
        var servers = _divisionInfo.Divisions[divisionIndex].GatewayServers;
        ServerBox.ItemsSource = servers;
        ServerBox.SelectedIndex = ClampIndex(GlobalConfig.Profile.GatewayIndex, servers.Count);
    }

    private static int ClampIndex(int index, int count) => count == 0 ? -1 : index >= 0 && index < count ? index : 0;

    private void OnDivisionSelected(object sender, SelectionChangedEventArgs e)
    {
        if (_loadingConnectionSelection || _divisionInfo == null || DivisionBox.SelectedIndex < 0)
            return;

        _loadingConnectionSelection = true;
        try
        {
            GlobalConfig.Profile.DivisionIndex = DivisionBox.SelectedIndex;
            PopulateServers(DivisionBox.SelectedIndex);
        }
        finally
        {
            _loadingConnectionSelection = false;
        }
    }

    private void OnServerSelected(object sender, SelectionChangedEventArgs e)
    {
        if (_loadingConnectionSelection || ServerBox.SelectedIndex < 0)
            return;

        GlobalConfig.Profile.GatewayIndex = ServerBox.SelectedIndex;
    }
}

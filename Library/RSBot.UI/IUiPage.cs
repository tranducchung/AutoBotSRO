namespace RSBot.UI;

public interface IUiPage
{
    string Key { get; }

    string Title { get; }

    UiPageGroup Group { get; }

    int GroupOrder { get; }

    int Order { get; }

    string Icon { get; }

    bool RequiresIngame { get; }

    bool IsAvailable { get; set; }

    object CreateView();

    void Translate();
}

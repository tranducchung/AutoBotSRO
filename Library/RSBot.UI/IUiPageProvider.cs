using System.Collections.Generic;

namespace RSBot.UI;

public interface IUiPageProvider
{
    IReadOnlyList<IUiPage> Pages { get; }
}

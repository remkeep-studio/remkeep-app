using RemkeepStudio.Core.Enums;

namespace RemkeepStudio.App.ViewModels.Dialogs;

/// <summary>One entry of the Operator list, with its icon.</summary>
public sealed record FilterOperatorItem(FilterOperator Operator, string Text, string Icon);

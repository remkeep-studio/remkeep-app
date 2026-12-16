using RemkeepStudio.Core.Models;

namespace RemkeepStudio.App.ViewModels.Dialogs;

public sealed record StreamGroupRow(string Group, long Consumers, long Pending, string LastDeliveredId, long? Lag, StreamGroupModel Model);

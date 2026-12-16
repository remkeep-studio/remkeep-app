using RemkeepStudio.App.Controls;

namespace RemkeepStudio.App.Views.Dialogs;

/// <summary>Shown by <see cref="Services.IDialogService.MessageAsync"/>.</summary>
public partial class MessageBoxWindow : DialogWindow
{
    public MessageBoxWindow()
    {
        InitializeComponent();
    }
}

using Avalonia.Controls;

namespace PassSecure2.Linux;

/// <summary>Janelas que devolvem um resultado (OK/Cancelar).</summary>
internal interface IDialogResult
{
    bool Result { get; }
}

internal static class Dialogs
{
    /// <summary>Mostra a janela e espera fechar. Com dono visível, fica presa a ele (modal);
    /// sem dono (chamada pela bandeja), abre sozinha no centro da tela.</summary>
    public static async Task<bool> ShowAsync<T>(T dialog, Window? owner) where T : Window, IDialogResult
    {
        if (owner is { IsVisible: true })
        {
            await dialog.ShowDialog(owner);
            return dialog.Result;
        }
        var done = new TaskCompletionSource<bool>();
        dialog.WindowStartupLocation = WindowStartupLocation.CenterScreen;
        dialog.Closed += (_, _) => done.TrySetResult(dialog.Result);
        dialog.Show();
        dialog.Activate();
        return await done.Task;
    }
}

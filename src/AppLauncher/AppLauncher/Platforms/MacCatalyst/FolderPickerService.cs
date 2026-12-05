using Foundation;
using UIKit;
using UniformTypeIdentifiers;

namespace AppLauncher.Services;

public static class FolderPickerService
{
    public static Task<string?> PickFolderAsync()
    {
        UIViewController? presenter = Platform.GetCurrentUIViewController();
        if (presenter is null)
        {
            return Task.FromResult<string?>(null);
        }

        TaskCompletionSource<string?> completion = new();

        UIDocumentPickerViewController picker = new(new[] { UTTypes.Folder }, asCopy: false)
        {
            AllowsMultipleSelection = false,
            ShouldShowFileExtensions = true
        };

        picker.DidPickDocumentAtUrls += (_, eventArgs) =>
        {
            NSUrl? url = eventArgs.Urls.FirstOrDefault();
            completion.TrySetResult(url?.Path);
        };

        picker.WasCancelled += (_, _) => completion.TrySetResult(null);

        presenter.PresentViewController(picker, true, null);
        return completion.Task;
    }
}

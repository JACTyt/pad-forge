using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using PadForge.App.Services;
using PadForge.Core.Profiles;

namespace PadForge.App.ViewModels;

public sealed record ProfileItem(string Path, Profile? Profile, string? Error)
{
    public string FileName => System.IO.Path.GetFileName(Path);
    public string Name => Profile?.Name ?? FileName;
    public bool IsValid => Profile is not null;

    public string Details => Profile is { } p
        ? $"{p.Target.ToDisplayName()} · {FileName}" +
          (p.AutoSwitch?.Processes is { Count: > 0 } procs ? L.F(" · авто: {0}", string.Join(", ", procs)) : "")
        : L.F("Помилка: {0}", Error);
}

public sealed partial class ProfilesViewModel(AppServices services) : PageViewModel
{
    public override string Title => L.T("Профілі");

    public ObservableCollection<ProfileItem> Items { get; } = [];

    public string Folder => services.Profiles.Directory;
    public string FolderText => L.F("Один файл — один профіль. Папка: {0}", Folder);

    /// <summary>Set by the view: shows a file picker and returns chosen paths.</summary>
    public Func<Task<IReadOnlyList<string>>>? PickFiles { get; set; }

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(DuplicateCommand), nameof(EditCommand), nameof(EditJsonCommand), nameof(DeleteCommand))]
    private ProfileItem? _selected;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsEditing))]
    private ProfileEditorViewModel? _editor;

    public bool IsEditing => Editor is not null;

    public override PageHelp.Topic? HelpTopic => IsEditing ? PageHelp.Topic.ProfileEditor : PageHelp.Topic.Profiles;

    partial void OnEditorChanged(ProfileEditorViewModel? value) => OnHelpTopicChanged();

    public override void OnDeactivated()
    {
        Editor?.Dispose();
        Editor = null;
    }

    [RelayCommand(CanExecute = nameof(HasValidSelection))]
    private void Edit() => OpenEditor(Selected!);

    private void OpenEditor(ProfileItem item)
    {
        Editor?.Dispose();
        Editor = new ProfileEditorViewModel(services, item.Path, item.Profile!, saved =>
        {
            Editor?.Dispose();
            Editor = null;
            if (saved) Message = L.F("Збережено «{0}».", item.Name);
            Reload();
        });
    }

    [ObservableProperty]
    private string? _message;

    public override void OnActivated() => Reload();

    [RelayCommand]
    private void Reload()
    {
        var keep = Selected?.Path;
        Items.Clear();
        foreach (var r in services.Profiles.LoadAll()) Items.Add(new ProfileItem(r.Path, r.Profile, r.Error));
        Selected = Items.FirstOrDefault(i => i.Path == keep);
    }

    [RelayCommand]
    private void Create()
    {
        var name = UniqueName(L.T("Новий профіль"));
        var path = services.Profiles.Save(new Profile { Name = name });
        Reload();
        Selected = Items.FirstOrDefault(i => i.Path == path);
        if (Selected is { IsValid: true } created) OpenEditor(created);
    }

    [RelayCommand(CanExecute = nameof(HasValidSelection))]
    private void Duplicate()
    {
        var copy = ProfileSerializer.Deserialize(ProfileSerializer.Serialize(Selected!.Profile!));
        copy.Name = UniqueName(copy.Name + L.T(" (копія)"));
        var path = services.Profiles.Save(copy);
        Reload();
        Selected = Items.FirstOrDefault(i => i.Path == path);
    }

    [RelayCommand(CanExecute = nameof(HasSelection))]
    private void EditJson() => Shell.Open(Selected!.Path);

    [RelayCommand(CanExecute = nameof(HasSelection))]
    private void Delete()
    {
        var item = Selected!;
        Shell.MoveToRecycleBin(item.Path);
        Message = L.F("«{0}» переміщено в кошик.", item.Name);
        Reload();
    }

    [RelayCommand]
    private void OpenFolder()
    {
        Directory.CreateDirectory(Folder);
        Shell.Open(Folder);
    }

    [RelayCommand]
    private async Task Import()
    {
        if (PickFiles is null) return;
        var imported = new List<string>();
        var errors = new List<string>();
        foreach (var file in await PickFiles())
        {
            try
            {
                var profile = ProfileSerializer.Deserialize(await File.ReadAllTextAsync(file));
                var target = System.IO.Path.Combine(Folder, System.IO.Path.GetFileName(file));
                if (File.Exists(target))
                {
                    profile.Name = UniqueName(profile.Name);
                    services.Profiles.Save(profile);
                }
                else
                {
                    services.Profiles.Save(profile, System.IO.Path.GetFileName(file));
                }
                imported.Add(profile.Name);
            }
            catch (Exception ex) when (ex is IOException or System.Text.Json.JsonException or ProfileValidationException)
            {
                errors.Add($"{System.IO.Path.GetFileName(file)}: {ex.Message}");
            }
        }
        Reload();
        Message = string.Join(Environment.NewLine,
            new[] { imported.Count > 0 ? L.F("Імпортовано: {0}", string.Join(", ", imported)) : null }
                .Concat(errors).Where(s => s is not null));
    }

    private bool HasSelection() => Selected is not null;
    private bool HasValidSelection() => Selected?.IsValid == true;

    private string UniqueName(string baseName)
    {
        var names = Items.Select(i => i.Name).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var files = Items.Select(i => i.FileName).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var name = baseName;
        for (var n = 2; names.Contains(name) || files.Contains(ProfileStore.ToFileName(name)); n++) name = $"{baseName} {n}";
        return name;
    }
}

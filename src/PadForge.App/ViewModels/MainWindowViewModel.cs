using CommunityToolkit.Mvvm.ComponentModel;
using PadForge.App.Services;

namespace PadForge.App.ViewModels;

public abstract class PageViewModel : ObservableObject
{
    public abstract string Title { get; }

    /// <summary>Topic for the page's "?" button; null hides the button. May change with the page's state.</summary>
    public virtual PageHelp.Topic? HelpTopic => null;

    public bool HasHelp => HelpTopic is not null;
    public string HelpTitle => HelpTopic is { } t ? PageHelp.Get(t).Title : "";
    public string HelpBody => HelpTopic is { } t ? PageHelp.Get(t).Body : "";

    /// <summary>Call when <see cref="HelpTopic"/> changes (e.g. an editor opened inside the page).</summary>
    protected void OnHelpTopicChanged()
    {
        OnPropertyChanged(nameof(HelpTopic));
        OnPropertyChanged(nameof(HasHelp));
        OnPropertyChanged(nameof(HelpTitle));
        OnPropertyChanged(nameof(HelpBody));
    }

    /// <summary>Called when the page becomes visible.</summary>
    public virtual void OnActivated()
    {
    }

    /// <summary>Called when another page is selected or the window closes.</summary>
    public virtual void OnDeactivated()
    {
    }
}

public sealed partial class MainWindowViewModel : ObservableObject
{
    public MainWindowViewModel(AppServices services)
    {
        Devices = new DevicesViewModel(services);
        Pages =
        [
            Devices,
            new TesterViewModel(services),
            new ProfilesViewModel(services),
            new DriversViewModel(services),
            new SettingsViewModel(services),
            new HelpViewModel(),
        ];

        // First launch: open the tutorial.
        if (!services.Settings.HelpShown)
        {
            SelectedPage = Pages[^1];
            services.Settings.HelpShown = true;
            try
            {
                services.SaveSettings();
            }
            catch (IOException)
            {
                // Shown again next time; harmless.
            }
        }
        else
        {
            SelectedPage = Devices;
        }

        Footer = services.Paths.IsPortable ? L.T("Portable-режим")
            : services.IsAgent ? L.T("Емуляція у фоновому агенті")
            : L.T("Емуляція в процесі вікна");
    }

    public DevicesViewModel Devices { get; }
    public IReadOnlyList<PageViewModel> Pages { get; }
    public string Footer { get; }

    [ObservableProperty]
    private PageViewModel _selectedPage = null!;

    partial void OnSelectedPageChanged(PageViewModel? oldValue, PageViewModel newValue)
    {
        oldValue?.OnDeactivated();
        newValue.OnActivated();
    }
}

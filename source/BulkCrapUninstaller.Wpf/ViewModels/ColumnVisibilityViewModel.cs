using BulkCrapUninstaller.Wpf.Services;

namespace BulkCrapUninstaller.Wpf.ViewModels
{
    public sealed class ColumnVisibilityViewModel : ObservableObject
    {
        private readonly ModernSettings _settings;

        public ColumnVisibilityViewModel(ModernSettings settings)
        {
            _settings = settings;
        }

        public bool ShowPublisher
        {
            get => _settings.Columns.ShowPublisher;
            set { if (_settings.Columns.ShowPublisher != value) { _settings.Columns.ShowPublisher = value; OnPropertyChanged(); _settings.Save(); } }
        }

        public bool ShowInstallLocation
        {
            get => _settings.Columns.ShowInstallLocation;
            set { if (_settings.Columns.ShowInstallLocation != value) { _settings.Columns.ShowInstallLocation = value; OnPropertyChanged(); _settings.Save(); } }
        }

        public bool ShowUninstallerKind
        {
            get => _settings.Columns.ShowUninstallerKind;
            set { if (_settings.Columns.ShowUninstallerKind != value) { _settings.Columns.ShowUninstallerKind = value; OnPropertyChanged(); _settings.Save(); } }
        }

        public bool ShowArchitecture
        {
            get => _settings.Columns.ShowArchitecture;
            set { if (_settings.Columns.ShowArchitecture != value) { _settings.Columns.ShowArchitecture = value; OnPropertyChanged(); _settings.Save(); } }
        }

        public bool ShowCertificate
        {
            get => _settings.Columns.ShowCertificate;
            set { if (_settings.Columns.ShowCertificate != value) { _settings.Columns.ShowCertificate = value; OnPropertyChanged(); _settings.Save(); } }
        }

        public bool ShowUninstallString
        {
            get => _settings.Columns.ShowUninstallString;
            set { if (_settings.Columns.ShowUninstallString != value) { _settings.Columns.ShowUninstallString = value; OnPropertyChanged(); _settings.Save(); } }
        }

        public bool ShowQuietUninstallString
        {
            get => _settings.Columns.ShowQuietUninstallString;
            set { if (_settings.Columns.ShowQuietUninstallString != value) { _settings.Columns.ShowQuietUninstallString = value; OnPropertyChanged(); _settings.Save(); } }
        }

        public bool ShowProductCode
        {
            get => _settings.Columns.ShowProductCode;
            set { if (_settings.Columns.ShowProductCode != value) { _settings.Columns.ShowProductCode = value; OnPropertyChanged(); _settings.Save(); } }
        }

        public bool ShowRegistryPath
        {
            get => _settings.Columns.ShowRegistryPath;
            set { if (_settings.Columns.ShowRegistryPath != value) { _settings.Columns.ShowRegistryPath = value; OnPropertyChanged(); _settings.Save(); } }
        }

        public bool ShowStartups
        {
            get => _settings.Columns.ShowStartups;
            set { if (_settings.Columns.ShowStartups != value) { _settings.Columns.ShowStartups = value; OnPropertyChanged(); _settings.Save(); } }
        }

        public bool ShowCustomNote
        {
            get => _settings.Columns.ShowCustomNote;
            set { if (_settings.Columns.ShowCustomNote != value) { _settings.Columns.ShowCustomNote = value; OnPropertyChanged(); _settings.Save(); } }
        }

        public void ResetToCleanDefaults()
        {
            ShowPublisher = false;
            ShowInstallLocation = false;
            ShowUninstallerKind = false;
            ShowArchitecture = false;
            ShowCertificate = false;
            ShowUninstallString = false;
            ShowQuietUninstallString = false;
            ShowProductCode = false;
            ShowRegistryPath = false;
            ShowStartups = false;
            ShowCustomNote = false;
        }
    }
}

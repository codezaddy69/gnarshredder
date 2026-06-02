using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Windows;
using System.Windows.Input;
using GnarShredder.Models.Core;
using GnarShredder.Services.Caching;
using GnarShredder.Services.Metadata;

namespace GnarShredder.ViewModels.Options;

/// <summary>
/// ViewModel for the Models tab. Handles model listing, sorting, filtering, and selection.
/// </summary>
public class ModelsTabViewModel : INotifyPropertyChanged
{
    private readonly ModelMetadataProvider _metadataProvider;
    private readonly AppConfig _config;
    
    private ObservableCollection<ModelInfo> _models = new();
    private ICollectionView? _filteredModels;
    private string _searchText = string.Empty;
    private string _sortColumn = "DisplayName";
    private bool _sortAscending = true;
    private bool _isLoading;
    private string? _errorMessage;
    private ModelInfo? _selectedModel;
    
    private string? _ownerFilter;
    private string? _modalityFilter;
    private bool? _freeFilter;

    public event PropertyChangedEventHandler? PropertyChanged;

    public ModelsTabViewModel(ModelMetadataProvider metadataProvider, AppConfig config)
    {
        _metadataProvider = metadataProvider ?? throw new ArgumentNullException(nameof(metadataProvider));
        _config = config ?? throw new ArgumentNullException(nameof(config));

        RefreshCommand = new RelayCommand(async () => await LoadModelsAsync(), () => !IsLoading);
        ToggleFavoriteCommand = new RelayCommand<ModelInfo>(ToggleFavorite);
        CopyIdCommand = new RelayCommand<ModelInfo>(CopyModelId);
        ClearFiltersCommand = new RelayCommand(ClearFilters);
        SelectModelCommand = new RelayCommand<ModelInfo>(SelectModel);

        _ = LoadModelsAsync();
    }

    #region Properties

    public ICollectionView? FilteredModels
    {
        get => _filteredModels;
        private set
        {
            if (_filteredModels != value)
            {
                _filteredModels = value;
                OnPropertyChanged();
            }
        }
    }

    public string SearchText
    {
        get => _searchText;
        set
        {
            if (_searchText != value)
            {
                _searchText = value;
                OnPropertyChanged();
                _filteredModels?.Refresh();
            }
        }
    }

    public string SortColumn
    {
        get => _sortColumn;
        set
        {
            if (_sortColumn != value)
            {
                _sortColumn = value;
                OnPropertyChanged();
                ApplySort();
            }
        }
    }

    public bool SortAscending
    {
        get => _sortAscending;
        set
        {
            if (_sortAscending != value)
            {
                _sortAscending = value;
                OnPropertyChanged();
                ApplySort();
            }
        }
    }

    public bool IsLoading
    {
        get => _isLoading;
        private set
        {
            if (_isLoading != value)
            {
                _isLoading = value;
                OnPropertyChanged();
                CommandManager.InvalidateRequerySuggested();
            }
        }
    }

    public string? ErrorMessage
    {
        get => _errorMessage;
        private set
        {
            if (_errorMessage != value)
            {
                _errorMessage = value;
                OnPropertyChanged();
                OnPropertyChanged(nameof(StatusText));
            }
        }
    }

    public ModelInfo? SelectedModel
    {
        get => _selectedModel;
        set
        {
            if (_selectedModel != value)
            {
                _selectedModel = value;
                OnPropertyChanged();
            }
        }
    }

    public int TotalCount => _models.Count;
    public int FilteredCount => _filteredModels?.Cast<ModelInfo>().Count() ?? 0;

    public string StatusText
    {
        get
        {
            if (IsLoading) return "Loading models...";
            if (!string.IsNullOrEmpty(ErrorMessage)) return ErrorMessage;
            return $"Showing {FilteredCount} of {TotalCount} models";
        }
    }

    // Filter properties
    public string? OwnerFilter
    {
        get => _ownerFilter;
        set { _ownerFilter = value; OnPropertyChanged(); _filteredModels?.Refresh(); OnPropertyChanged(nameof(FilteredCount)); OnPropertyChanged(nameof(StatusText)); }
    }

    public string? ModalityFilter
    {
        get => _modalityFilter;
        set { _modalityFilter = value; OnPropertyChanged(); _filteredModels?.Refresh(); OnPropertyChanged(nameof(FilteredCount)); OnPropertyChanged(nameof(StatusText)); }
    }

    public bool? FreeFilter
    {
        get => _freeFilter;
        set { _freeFilter = value; OnPropertyChanged(); _filteredModels?.Refresh(); OnPropertyChanged(nameof(FilteredCount)); OnPropertyChanged(nameof(StatusText)); }
    }

    public ObservableCollection<string> AvailableOwners { get; } = new();
    public ObservableCollection<string> AvailableModalities { get; } = new();

    // Sort options for binding
    public ObservableCollection<SortOption> SortOptions { get; } = new()
    {
        new SortOption("DisplayName", "Display Name"),
        new SortOption("Id", "Model ID"),
        new SortOption("Owner", "Owner"),
        new SortOption("CreatedAt", "Created Date"),
        new SortOption("ContextLength", "Context Length"),
        new SortOption("MaxOutputTokens", "Max Output"),
        new SortOption("Modality", "Modality"),
        new SortOption("IsFree", "Free Tier"),
        new SortOption("PricingTier", "Pricing Tier"),
        new SortOption("SupportsTools", "Tool Support"),
        new SortOption("SupportsVision", "Vision Support"),
        new SortOption("ModelFamily", "Model Family"),
        new SortOption("LastUsed", "Last Used"),
        new SortOption("UsageCount", "Usage Count"),
        new SortOption("Description", "Description")
    };

    #endregion

    #region Commands

    public ICommand RefreshCommand { get; }
    public ICommand ToggleFavoriteCommand { get; }
    public ICommand CopyIdCommand { get; }
    public ICommand ClearFiltersCommand { get; }
    public ICommand SelectModelCommand { get; }

    #endregion

    #region Public Methods

    public async Task LoadModelsAsync()
    {
        if (IsLoading) return;

        try
        {
            IsLoading = true;
            ErrorMessage = null;

            List<ModelInfo> models;

            if (string.IsNullOrWhiteSpace(_config.NvidiaApiKey))
            {
                models = _metadataProvider.GetKnownFreeModels();
                if (_config.ShowFreeModelsOnly)
                    models = models.Where(m => m.IsFree).ToList();
                models = models.OrderBy(m => m.Id).Take(_config.ModelListCount > 0 ? _config.ModelListCount : 100).ToList();
            }
            else
            {
                models = await _metadataProvider.GetModelsAsync(
                    _config.NvidiaApiKey,
                    _config.NvidiaBaseUrl,
                    showFreeOnly: _config.ShowFreeModelsOnly,
                    maxModels: _config.ModelListCount > 0 ? _config.ModelListCount : 100,
                    sortBy: _config.NvidiaModelSort
                );
            }

            _models.Clear();
            foreach (var model in models)
            {
                _models.Add(model);
            }

            // Set up filtered view
            FilteredModels = System.Windows.Data.CollectionViewSource.GetDefaultView(_models);
            FilteredModels.Filter = FilterPredicate;
            ApplySort();
            UpdateFilterOptions();

            OnPropertyChanged(nameof(TotalCount));
            OnPropertyChanged(nameof(FilteredCount));
            OnPropertyChanged(nameof(StatusText));
        }
        catch (Exception ex)
        {
            ErrorMessage = $"Failed to load: {ex.Message}";
            OnPropertyChanged(nameof(StatusText));
        }
        finally
        {
            IsLoading = false;
            OnPropertyChanged(nameof(StatusText));
        }
    }

    #endregion

    #region Private Methods

    private void UpdateFilterOptions()
    {
        AvailableOwners.Clear();
        AvailableModalities.Clear();

        foreach (var owner in _models.Select(m => m.Owner).Distinct().OrderBy(o => o))
            AvailableOwners.Add(owner);
        foreach (var modality in _models.Select(m => m.Modality).Distinct().OrderBy(m => m))
            AvailableModalities.Add(modality);
    }

    private bool FilterPredicate(object obj)
    {
        if (obj is not ModelInfo model) return false;

        if (!string.IsNullOrWhiteSpace(_searchText) && !model.MatchesSearch(_searchText))
            return false;
        if (!string.IsNullOrEmpty(_ownerFilter) && model.Owner != _ownerFilter)
            return false;
        if (!string.IsNullOrEmpty(_modalityFilter) && model.Modality != _modalityFilter)
            return false;
        if (_freeFilter.HasValue && model.IsFree != _freeFilter.Value)
            return false;

        return true;
    }

    private void ApplySort()
    {
        if (_filteredModels == null) return;

        _filteredModels.SortDescriptions.Clear();
        var direction = _sortAscending ? ListSortDirection.Ascending : ListSortDirection.Descending;
        _filteredModels.SortDescriptions.Add(new SortDescription(_sortColumn, direction));
    }

    private void SelectModel(ModelInfo? model)
    {
        if (model == null) return;
        SelectedModel = model;
        _config.NvidiaModel = model.Id;
    }

    private void ToggleFavorite(ModelInfo? model)
    {
        if (model == null) return;

        var index = _models.IndexOf(model);
        if (index >= 0)
        {
            var updated = model.WithFavorite(!model.IsFavorite);
            _models[index] = updated;
            if (SelectedModel?.Id == model.Id)
                SelectedModel = updated;
        }
    }

    private void CopyModelId(ModelInfo? model)
    {
        if (model == null) return;
        System.Windows.Clipboard.SetText(model.Id);
    }

    private void ClearFilters()
    {
        _searchText = string.Empty;
        _ownerFilter = null;
        _modalityFilter = null;
        _freeFilter = null;
        OnPropertyChanged(nameof(SearchText));
        OnPropertyChanged(nameof(OwnerFilter));
        OnPropertyChanged(nameof(ModalityFilter));
        OnPropertyChanged(nameof(FreeFilter));
        _filteredModels?.Refresh();
        OnPropertyChanged(nameof(FilteredCount));
        OnPropertyChanged(nameof(StatusText));
    }

    protected void OnPropertyChanged([CallerMemberName] string? propertyName = null)
    {
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
    }

    #endregion
}

/// <summary>
/// Sort option display item.
/// </summary>
public record SortOption(string Column, string DisplayName);

/// <summary>
/// Simple relay command.
/// </summary>
public class RelayCommand : ICommand
{
    private readonly Action _execute;
    private readonly Func<bool>? _canExecute;

    public RelayCommand(Action execute, Func<bool>? canExecute = null)
    {
        _execute = execute ?? throw new ArgumentNullException(nameof(execute));
        _canExecute = canExecute;
    }

    public event EventHandler? CanExecuteChanged
    {
        add => CommandManager.RequerySuggested += value;
        remove => CommandManager.RequerySuggested -= value;
    }

    public bool CanExecute(object? parameter) => _canExecute?.Invoke() ?? true;
    public void Execute(object? parameter) => _execute();
}

/// <summary>
/// Generic relay command.
/// </summary>
public class RelayCommand<T> : ICommand
{
    private readonly Action<T?> _execute;
    private readonly Func<T?, bool>? _canExecute;

    public RelayCommand(Action<T?> execute, Func<T?, bool>? canExecute = null)
    {
        _execute = execute ?? throw new ArgumentNullException(nameof(execute));
        _canExecute = canExecute;
    }

    public event EventHandler? CanExecuteChanged
    {
        add => CommandManager.RequerySuggested += value;
        remove => CommandManager.RequerySuggested -= value;
    }

    public bool CanExecute(object? parameter) => _canExecute?.Invoke((T?)parameter) ?? true;
    public void Execute(object? parameter) => _execute((T?)parameter);
}
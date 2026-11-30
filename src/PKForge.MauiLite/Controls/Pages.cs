using Microsoft.Maui.Graphics;
using Microsoft.Maui.Layouts;
using PKForge.MauiLite;

namespace Microsoft.Maui.Controls;

public interface INavigation
{
    IReadOnlyList<Page> ModalStack { get; }
    IReadOnlyList<Page> NavigationStack { get; }
    void InsertPageBefore(Page page, Page before);
    Task<Page?> PopAsync();
    Task<Page?> PopAsync(bool animated);
    Task<Page?> PopModalAsync();
    Task<Page?> PopModalAsync(bool animated);
    Task PopToRootAsync();
    Task PopToRootAsync(bool animated);
    Task PushAsync(Page page);
    Task PushAsync(Page page, bool animated);
    Task PushModalAsync(Page page);
    Task PushModalAsync(Page page, bool animated);
    void RemovePage(Page page);
}

/// <summary>MAUI's page: a screen with appearing and disappearing callbacks.</summary>
public partial class Page : VisualElement
{
    public static readonly BindableProperty TitleProperty = BindableProperty.Create(nameof(Title), typeof(string), typeof(Page), null);
    public static readonly BindableProperty PaddingProperty = BindableProperty.Create(nameof(Padding), typeof(Thickness), typeof(Page), Thickness.Zero).Measured();
    public static readonly BindableProperty IsBusyProperty = BindableProperty.Create(nameof(IsBusy), typeof(bool), typeof(Page), false);

    bool _appeared;

    public string? Title { get => (string?)GetValue(TitleProperty); set => SetValue(TitleProperty, value); }
    public Thickness Padding { get => (Thickness)GetValue(PaddingProperty)!; set => SetValue(PaddingProperty, value); }
    public bool IsBusy { get => (bool)GetValue(IsBusyProperty)!; set => SetValue(IsBusyProperty, value); }

    public event EventHandler? Appearing;
    public event EventHandler? Disappearing;

    /// <summary>The navigation of the nearest navigation page holding this page.</summary>
    public INavigation Navigation
    {
        get
        {
            for (Element? e = this; e is not null; e = e.Parent)
                if (e is NavigationPage navigation)
                    return navigation;
            return NoNavigation.Instance;
        }
    }

    protected virtual void OnAppearing()
    {
    }

    protected virtual void OnDisappearing()
    {
    }

    protected virtual bool OnBackButtonPressed() => false;

    public bool SendBackButtonPressed() => OnBackButtonPressed();

    internal virtual void SendAppearing()
    {
        if (_appeared)
            return;
        _appeared = true;
        OnAppearing();
        Appearing?.Invoke(this, EventArgs.Empty);
    }

    internal virtual void SendDisappearing()
    {
        if (!_appeared)
            return;
        _appeared = false;
        OnDisappearing();
        Disappearing?.Invoke(this, EventArgs.Empty);
    }

    internal bool HasAppeared => _appeared;

    sealed class NoNavigation : INavigation
    {
        public static readonly NoNavigation Instance = new();

        static InvalidOperationException NotInNavigationPage() => new("This page is not inside a NavigationPage.");

        public IReadOnlyList<Page> ModalStack => [];
        public IReadOnlyList<Page> NavigationStack => [];
        public void InsertPageBefore(Page page, Page before) => throw NotInNavigationPage();
        public Task<Page?> PopAsync() => Task.FromResult<Page?>(null);
        public Task<Page?> PopAsync(bool animated) => PopAsync();
        public Task<Page?> PopModalAsync() => Task.FromResult<Page?>(null);
        public Task<Page?> PopModalAsync(bool animated) => PopModalAsync();
        public Task PopToRootAsync() => Task.CompletedTask;
        public Task PopToRootAsync(bool animated) => Task.CompletedTask;
        public Task PushAsync(Page page) => throw NotInNavigationPage();
        public Task PushAsync(Page page, bool animated) => throw NotInNavigationPage();
        public Task PushModalAsync(Page page) => throw NotInNavigationPage();
        public Task PushModalAsync(Page page, bool animated) => throw NotInNavigationPage();
        public void RemovePage(Page page) => throw NotInNavigationPage();
    }
}

/// <summary>MAUI's content page: one view, inside the page's padding.</summary>
public class ContentPage : Page, IContentView
{
    View? _content;

    public View? Content
    {
        get => _content;
        set
        {
            if (ReferenceEquals(_content, value))
                return;
            if (_content is not null && ReferenceEquals(_content.Parent, this))
                _content.Parent = null;
            _content = value;
            if (value is not null)
                value.Parent = this;
            OnPropertyChanged();
            InvalidateLayout();
        }
    }

    object? IContentView.Content => _content;
    IView? IContentView.PresentedContent => _content;
    Thickness IPadding.Padding => Padding;

    internal override Size MeasureNative(double widthConstraint, double heightConstraint) =>
        this.MeasureContent(Padding, widthConstraint, heightConstraint);

    internal override void ArrangeContent(Rect bounds) => ((IContentView)this).ArrangeContent(bounds);

    internal override IEnumerable<VisualElement> VisualChildren => _content is null ? [] : [_content];
}

/// <summary>MAUI's navigation page: a stack of pages, of which the top one shows.</summary>
public class NavigationPage : Page, INavigation
{
    public static readonly BindableProperty HasNavigationBarProperty = BindableProperty.CreateAttached("HasNavigationBar", typeof(bool), typeof(NavigationPage), true);
    public static readonly BindableProperty HasBackButtonProperty = BindableProperty.CreateAttached("HasBackButton", typeof(bool), typeof(NavigationPage), true);
    public static readonly BindableProperty BarBackgroundColorProperty = BindableProperty.Create(nameof(BarBackgroundColor), typeof(Color), typeof(NavigationPage), null);
    public static readonly BindableProperty BarTextColorProperty = BindableProperty.Create(nameof(BarTextColor), typeof(Color), typeof(NavigationPage), null);

    readonly List<Page> _stack = [];
    readonly List<Page> _modal = [];

    public NavigationPage()
    {
    }

    public NavigationPage(Page root)
    {
        ArgumentNullException.ThrowIfNull(root);
        _stack.Add(root);
        root.Parent = this;
    }

    public static bool GetHasNavigationBar(BindableObject page) => (bool)page.GetValue(HasNavigationBarProperty)!;
    public static void SetHasNavigationBar(BindableObject page, bool value) => page.SetValue(HasNavigationBarProperty, value);
    public static bool GetHasBackButton(BindableObject page) => (bool)page.GetValue(HasBackButtonProperty)!;
    public static void SetHasBackButton(BindableObject page, bool value) => page.SetValue(HasBackButtonProperty, value);

    public Color? BarBackgroundColor { get => (Color?)GetValue(BarBackgroundColorProperty); set => SetValue(BarBackgroundColorProperty, value); }
    public Color? BarTextColor { get => (Color?)GetValue(BarTextColorProperty); set => SetValue(BarTextColorProperty, value); }

    public Page CurrentPage => _modal.Count > 0 ? _modal[^1] : _stack[^1];
    public Page RootPage => _stack[0];

    public IReadOnlyList<Page> NavigationStack => _stack;
    public IReadOnlyList<Page> ModalStack => _modal;

    public event EventHandler<NavigationEventArgs>? Pushed;
    public event EventHandler<NavigationEventArgs>? Popped;

    public Task PushAsync(Page page) => PushAsync(page, true);

    public Task PushAsync(Page page, bool animated)
    {
        var leaving = CurrentPage;
        Show(page, _stack);
        Pushed?.Invoke(this, new NavigationEventArgs(page));
        return Transition(animated, leaving, page, Move.Push);
    }

    public Task PushModalAsync(Page page) => PushModalAsync(page, true);

    public Task PushModalAsync(Page page, bool animated)
    {
        var leaving = CurrentPage;
        Show(page, _modal);
        return Transition(animated, leaving, page, Move.ModalIn);
    }

    public Task<Page?> PopAsync() => PopAsync(true);

    public async Task<Page?> PopAsync(bool animated)
    {
        if (_modal.Count > 0 || _stack.Count <= 1)
            return null;
        var page = Hide(_stack);
        Popped?.Invoke(this, new NavigationEventArgs(page));
        await Transition(animated, page, CurrentPage, Move.Pop);
        return page;
    }

    public Task<Page?> PopModalAsync() => PopModalAsync(true);

    public async Task<Page?> PopModalAsync(bool animated)
    {
        if (_modal.Count == 0)
            return null;
        var page = Hide(_modal);
        await Transition(animated, page, CurrentPage, Move.ModalOut);
        return page;
    }

    public Task PopToRootAsync() => PopToRootAsync(true);

    // One animation from the top page to the root, as MAUI's; a modal on top stops it (PopAsync then pops nothing).
    public async Task PopToRootAsync(bool animated)
    {
        var top = CurrentPage;
        while (_stack.Count > 1 && _modal.Count == 0)
            await PopAsync(false);
        await Transition(animated, top, CurrentPage, Move.Pop);
    }

    public void InsertPageBefore(Page page, Page before)
    {
        var index = _stack.IndexOf(before);
        if (index < 0)
            throw new ArgumentException("The page to insert before is not on the navigation stack.", nameof(before));
        _stack.Insert(index, page);
        page.Parent = this;
    }

    public void RemovePage(Page page)
    {
        if (ReferenceEquals(page, CurrentPage))
        {
            _ = PopAsync();
            return;
        }
        if (_stack.Remove(page))
            page.Parent = null;
    }

    // MAUI's order: navigating-from, disappearing, appearing, navigated-from, navigated-to.
    void Show(Page page, List<Page> stack)
    {
        ArgumentNullException.ThrowIfNull(page);
        var previous = CurrentPage;
        previous.SendNavigatingFrom(new NavigatingFromEventArgs(page, NavigationType.Push));
        previous.SendDisappearing();
        stack.Add(page);
        page.Parent = this;
        if (HasAppeared)
            page.SendAppearing();
        previous.SendNavigatedFrom(new NavigatedFromEventArgs(page, NavigationType.Push));
        page.SendNavigatedTo(new NavigatedToEventArgs(previous, NavigationType.Push));
        InvalidateLayout();
    }

    Page Hide(List<Page> stack)
    {
        var page = stack[^1];
        var below = stack.Count > 1 ? stack[^2] : _stack[^1];
        page.SendNavigatingFrom(new NavigatingFromEventArgs(below, NavigationType.Pop));
        page.SendDisappearing();
        stack.RemoveAt(stack.Count - 1);
        page.Parent = null;
        if (HasAppeared)
            CurrentPage.SendAppearing();
        page.SendNavigatedFrom(new NavigatedFromEventArgs(CurrentPage, NavigationType.Pop));
        CurrentPage.SendNavigatedTo(new NavigatedToEventArgs(page, NavigationType.Pop));
        InvalidateLayout();
        return page;
    }

    protected override bool OnBackButtonPressed()
    {
        if (CurrentPage.SendBackButtonPressed())
            return true;
        if (_modal.Count > 0)
        {
            Hide(_modal);
            return true;
        }
        if (_stack.Count > 1)
        {
            _ = PopAsync();
            return true;
        }
        return false;
    }

    internal override void SendAppearing()
    {
        base.SendAppearing();
        CurrentPage.SendAppearing();
    }

    internal override void SendDisappearing()
    {
        CurrentPage.SendDisappearing();
        base.SendDisappearing();
    }

    // shortcut: no navigation bar is drawn; every PKForge page in phase 1 hides it. Draw one when a shown page keeps it.
    internal override Size MeasureNative(double widthConstraint, double heightConstraint)
    {
        CurrentPage.Measure(widthConstraint, heightConstraint);
        return new Size(double.IsInfinity(widthConstraint) ? CurrentPage.DesiredSize.Width : widthConstraint,
            double.IsInfinity(heightConstraint) ? CurrentPage.DesiredSize.Height : heightConstraint);
    }

    internal override void ArrangeContent(Rect bounds)
    {
        CurrentPage.Arrange(bounds);
        _leaving?.Arrange(bounds);
    }

    // While a page change animates, the page leaving is drawn too: under the new page on a push, over it on a pop.
    internal override IEnumerable<VisualElement> VisualChildren =>
        _leaving is null ? [CurrentPage] : _leavingOnTop ? [CurrentPage, _leaving] : [_leaving, CurrentPage];

    enum Move { Push, Pop, ModalIn, ModalOut }

    Page? _leaving, _entering;
    bool _leavingOnTop, _leavingWasInputTransparent;
    int _transition;

    // MAUI's Android animations: nav_default_* (each page slides half the width and fades, config_mediumAnimTime
    // 400 ms) and nav_modal_default_* (from the bottom, 300 ms), with Android's default accelerate-decelerate curve.
    async Task Transition(bool animated, Page leaving, Page entering, Move move)
    {
        var id = ++_transition;
        Settle();
        if (!animated || !PageTransitions.Enabled || ReferenceEquals(leaving, entering))
            return;
        _leaving = leaving;
        _entering = entering;
        _leavingOnTop = move is Move.Pop or Move.ModalOut;
        _leavingWasInputTransparent = leaving.InputTransparent;
        leaving.InputTransparent = true;
        // A popped page keeps drawing until it is gone, as on Android.
        leaving.Parent ??= this;
        InvalidateLayout();
        var (width, height) = (Width, Height);
        // Awaited on the UI loop: the page settles on the UI thread, the frame after the last step.
        await Tween.Run(move is Move.ModalIn or Move.ModalOut ? 300u : 400u, Easing.SinInOut, t =>
        {
            if (id != _transition)
                return;
            switch (move)
            {
                case Move.Push:
                    Slide(entering, width / 2 * (1 - t), t);
                    Slide(leaving, -width / 2 * t, 1 - t);
                    break;
                case Move.Pop:
                    Slide(entering, -width / 2 * (1 - t), t);
                    Slide(leaving, width / 2 * t, 1 - t);
                    break;
                case Move.ModalIn:
                    entering.TranslationY = height * (1 - t);
                    break;
                case Move.ModalOut:
                    leaving.TranslationY = height * t;
                    break;
            }
        });
        if (id == _transition)
            Settle();
    }

    static void Slide(Page page, double x, double opacity)
    {
        page.TranslationX = x;
        page.Opacity = opacity;
    }

    // Ends a page change at once: both pages back at rest, only the current page drawn.
    void Settle()
    {
        if (_leaving is not { } leaving)
            return;
        foreach (var page in new[] { leaving, _entering! })
        {
            page.TranslationX = 0;
            page.TranslationY = 0;
            page.Opacity = 1;
        }
        leaving.InputTransparent = _leavingWasInputTransparent;
        if (!_stack.Contains(leaving) && !_modal.Contains(leaving))
            leaving.Parent = null;
        _leaving = _entering = null;
        InvalidateLayout();
    }

    internal override IEnumerable<BindableObject> InheritingChildren => [.. _stack, .. _modal];
}

public class NavigationEventArgs(Page page) : EventArgs
{
    public Page Page { get; } = page;
}

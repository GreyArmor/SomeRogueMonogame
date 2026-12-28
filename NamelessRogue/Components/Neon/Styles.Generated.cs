//Code for Neon/Styles (Container)
using Gum;
using Gum.Converters;
using Gum.DataTypes;
using Gum.GueDeriving;
using Gum.Managers;
using Gum.Wireframe;
using GumRuntime;
using RenderingLibrary.Graphics;
using System.Linq;
namespace NamelessRogue.Components.Neon;
partial class Styles : global::Gum.Forms.Controls.FrameworkElement
{
    #if UNITY_5_3_OR_NEWER && !GUM_NO_UNITY_ENGINE
    [global::UnityEngine.RuntimeInitializeOnLoadMethod(global::UnityEngine.RuntimeInitializeLoadType.SubsystemRegistration)]
    #else
    [global::System.Runtime.CompilerServices.ModuleInitializer]
    #endif
    public static void RegisterRuntimeType()
    {
        var template = new global::Gum.Forms.VisualTemplate((vm, createForms) =>
        {
            var visual = new global::Gum.GueDeriving.ContainerRuntime();
            var element = ObjectFinder.Self.GetElementSave("Neon/Styles") ?? throw new global::System.InvalidOperationException("Could not find an element named Neon/Styles - did you forget to load a Gum project?");
            element.SetGraphicalUiElement(visual, global::RenderingLibrary.SystemManagers.Default);
            if(createForms) visual.FormsControlAsObject = new Styles(visual);
            return visual;
        });
        global::Gum.Forms.Controls.FrameworkElement.DefaultFormsTemplates[typeof(Styles)] = template;
        ElementSaveExtensions.RegisterGueInstantiation("Neon/Styles", () => 
        {
            var gue = template.CreateContent(null, true) as InteractiveGue;
            return gue;
        });
    }
    public ContainerRuntime Colors { get; protected set; }
    public RectangleRuntime Accent { get; protected set; }
    public RectangleRuntime AccentDim { get; protected set; }
    public RectangleRuntime Background { get; protected set; }
    public RectangleRuntime Border { get; protected set; }
    public RectangleRuntime BorderHover { get; protected set; }
    public RectangleRuntime ButtonHoverFill { get; protected set; }
    public RectangleRuntime ButtonPushedFill { get; protected set; }
    public RectangleRuntime CheckedFill { get; protected set; }
    public RectangleRuntime CheckedHoverFill { get; protected set; }
    public RectangleRuntime CheckedPushedFill { get; protected set; }
    public RectangleRuntime CloseFill { get; protected set; }
    public RectangleRuntime Danger { get; protected set; }
    public RectangleRuntime Disabled { get; protected set; }
    public RectangleRuntime DisabledBorder { get; protected set; }
    public RectangleRuntime Divider { get; protected set; }
    public RectangleRuntime FocusRing { get; protected set; }
    public RectangleRuntime Glow { get; protected set; }
    public RectangleRuntime GlowMedium { get; protected set; }
    public RectangleRuntime GlowStrong { get; protected set; }
    public RectangleRuntime GlowSubtle { get; protected set; }
    public RectangleRuntime Muted { get; protected set; }
    public RectangleRuntime Placeholder { get; protected set; }
    public RectangleRuntime ScrollThumbHover { get; protected set; }
    public RectangleRuntime SliderThumbShadow { get; protected set; }
    public RectangleRuntime Surface1 { get; protected set; }
    public RectangleRuntime Surface2 { get; protected set; }
    public RectangleRuntime Text { get; protected set; }
    public RectangleRuntime White { get; protected set; }
    public RectangleRuntime WindowShadow { get; protected set; }
    public TextRuntime Normal { get; protected set; }
    public TextRuntime Strong { get; protected set; }
    public ContainerRuntime TextStyles { get; protected set; }

    public Styles(InteractiveGue visual) : base(visual)
    {
    }
    public Styles()
    {



    }
    protected override void ReactToVisualChanged()
    {
        base.ReactToVisualChanged();
        Colors = this.Visual?.GetGraphicalUiElementByName("Colors") as global::Gum.GueDeriving.ContainerRuntime;
        Accent = this.Visual?.GetGraphicalUiElementByName("Accent") as global::Gum.GueDeriving.RectangleRuntime;
        AccentDim = this.Visual?.GetGraphicalUiElementByName("AccentDim") as global::Gum.GueDeriving.RectangleRuntime;
        Background = this.Visual?.GetGraphicalUiElementByName("Background") as global::Gum.GueDeriving.RectangleRuntime;
        Border = this.Visual?.GetGraphicalUiElementByName("Border") as global::Gum.GueDeriving.RectangleRuntime;
        BorderHover = this.Visual?.GetGraphicalUiElementByName("BorderHover") as global::Gum.GueDeriving.RectangleRuntime;
        ButtonHoverFill = this.Visual?.GetGraphicalUiElementByName("ButtonHoverFill") as global::Gum.GueDeriving.RectangleRuntime;
        ButtonPushedFill = this.Visual?.GetGraphicalUiElementByName("ButtonPushedFill") as global::Gum.GueDeriving.RectangleRuntime;
        CheckedFill = this.Visual?.GetGraphicalUiElementByName("CheckedFill") as global::Gum.GueDeriving.RectangleRuntime;
        CheckedHoverFill = this.Visual?.GetGraphicalUiElementByName("CheckedHoverFill") as global::Gum.GueDeriving.RectangleRuntime;
        CheckedPushedFill = this.Visual?.GetGraphicalUiElementByName("CheckedPushedFill") as global::Gum.GueDeriving.RectangleRuntime;
        CloseFill = this.Visual?.GetGraphicalUiElementByName("CloseFill") as global::Gum.GueDeriving.RectangleRuntime;
        Danger = this.Visual?.GetGraphicalUiElementByName("Danger") as global::Gum.GueDeriving.RectangleRuntime;
        Disabled = this.Visual?.GetGraphicalUiElementByName("Disabled") as global::Gum.GueDeriving.RectangleRuntime;
        DisabledBorder = this.Visual?.GetGraphicalUiElementByName("DisabledBorder") as global::Gum.GueDeriving.RectangleRuntime;
        Divider = this.Visual?.GetGraphicalUiElementByName("Divider") as global::Gum.GueDeriving.RectangleRuntime;
        FocusRing = this.Visual?.GetGraphicalUiElementByName("FocusRing") as global::Gum.GueDeriving.RectangleRuntime;
        Glow = this.Visual?.GetGraphicalUiElementByName("Glow") as global::Gum.GueDeriving.RectangleRuntime;
        GlowMedium = this.Visual?.GetGraphicalUiElementByName("GlowMedium") as global::Gum.GueDeriving.RectangleRuntime;
        GlowStrong = this.Visual?.GetGraphicalUiElementByName("GlowStrong") as global::Gum.GueDeriving.RectangleRuntime;
        GlowSubtle = this.Visual?.GetGraphicalUiElementByName("GlowSubtle") as global::Gum.GueDeriving.RectangleRuntime;
        Muted = this.Visual?.GetGraphicalUiElementByName("Muted") as global::Gum.GueDeriving.RectangleRuntime;
        Placeholder = this.Visual?.GetGraphicalUiElementByName("Placeholder") as global::Gum.GueDeriving.RectangleRuntime;
        ScrollThumbHover = this.Visual?.GetGraphicalUiElementByName("ScrollThumbHover") as global::Gum.GueDeriving.RectangleRuntime;
        SliderThumbShadow = this.Visual?.GetGraphicalUiElementByName("SliderThumbShadow") as global::Gum.GueDeriving.RectangleRuntime;
        Surface1 = this.Visual?.GetGraphicalUiElementByName("Surface1") as global::Gum.GueDeriving.RectangleRuntime;
        Surface2 = this.Visual?.GetGraphicalUiElementByName("Surface2") as global::Gum.GueDeriving.RectangleRuntime;
        Text = this.Visual?.GetGraphicalUiElementByName("Text") as global::Gum.GueDeriving.RectangleRuntime;
        White = this.Visual?.GetGraphicalUiElementByName("White") as global::Gum.GueDeriving.RectangleRuntime;
        WindowShadow = this.Visual?.GetGraphicalUiElementByName("WindowShadow") as global::Gum.GueDeriving.RectangleRuntime;
        Normal = this.Visual?.GetGraphicalUiElementByName("Normal") as global::Gum.GueDeriving.TextRuntime;
        Strong = this.Visual?.GetGraphicalUiElementByName("Strong") as global::Gum.GueDeriving.TextRuntime;
        TextStyles = this.Visual?.GetGraphicalUiElementByName("TextStyles") as global::Gum.GueDeriving.ContainerRuntime;
        CustomInitialize();
    }
    //Not assigning variables because Object Instantiation Type is set to By Name rather than Fully In Code
    partial void CustomInitialize();
}

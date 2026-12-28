//Code for OptionsScreen
using Gum;
using Gum.Converters;
using Gum.DataTypes;
using Gum.GueDeriving;
using Gum.Managers;
using Gum.Wireframe;
using GumRuntime;
using NamelessRogue.Components.Neon.Controls;
using RenderingLibrary.Graphics;
using System.Linq;
namespace NamelessRogue.Screens;
partial class OptionsScreen : global::Gum.Forms.Controls.FrameworkElement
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
            var element = ObjectFinder.Self.GetElementSave("OptionsScreen") ?? throw new global::System.InvalidOperationException("Could not find an element named OptionsScreen - did you forget to load a Gum project?");
            element.SetGraphicalUiElement(visual, global::RenderingLibrary.SystemManagers.Default);
            if(createForms) visual.FormsControlAsObject = new OptionsScreen(visual);
            visual.Width = 0;
            visual.WidthUnits = global::Gum.DataTypes.DimensionUnitType.RelativeToParent;
            visual.Height = 0;
            visual.HeightUnits = global::Gum.DataTypes.DimensionUnitType.RelativeToParent;
            visual.HasEvents = false;
            return visual;
        });
        global::Gum.Forms.Controls.FrameworkElement.DefaultFormsTemplates[typeof(OptionsScreen)] = template;
        ElementSaveExtensions.RegisterGueInstantiation("OptionsScreen", () => 
        {
            var gue = template.CreateContent(null, true) as InteractiveGue;
            return gue;
        });
    }
    public ContainerRuntime MenuItems { get; protected set; }
    public Button BackButton { get; protected set; }
    public Button ApplyButton { get; protected set; }
    public CheckBox FullScreenCheckbox { get; protected set; }
    public CheckBox VSyncCheckbox { get; protected set; }
    public CheckBox MultisamplingCheckbox { get; protected set; }
    public CheckBox MuteCheckbox { get; protected set; }
    public Label WidthLabel { get; protected set; }
    public TextBox WidthBox { get; protected set; }
    public Label HeightLabel { get; protected set; }
    public TextBox HeightBox { get; protected set; }
    public Label FontSizeLabel { get; protected set; }
    public Slider FontSizeSlider { get; protected set; }
    public Label ZoomLabel { get; protected set; }
    public Slider ZoomSlider { get; protected set; }
    public Label HudWidthLabel { get; protected set; }
    public Slider HudWidthSlider { get; protected set; }
    public Label MasterVolumeLabel { get; protected set; }
    public Slider MasterVolumeSlider { get; protected set; }
    public Label MusicLabel { get; protected set; }
    public Slider MusicSlider { get; protected set; }
    public Label SFXLabel { get; protected set; }
    public Slider SFXSlider { get; protected set; }

    public OptionsScreen(InteractiveGue visual) : base(visual)
    {
    }
    public OptionsScreen()
    {



    }
    protected override void ReactToVisualChanged()
    {
        base.ReactToVisualChanged();
        MenuItems = this.Visual?.GetGraphicalUiElementByName("MenuItems") as global::Gum.GueDeriving.ContainerRuntime;
        BackButton = global::Gum.Forms.GraphicalUiElementFormsExtensions.FindFormsControl<Button>(this.Visual,"BackButton");
        ApplyButton = global::Gum.Forms.GraphicalUiElementFormsExtensions.FindFormsControl<Button>(this.Visual,"ApplyButton");
        FullScreenCheckbox = global::Gum.Forms.GraphicalUiElementFormsExtensions.FindFormsControl<CheckBox>(this.Visual,"FullScreenCheckbox");
        VSyncCheckbox = global::Gum.Forms.GraphicalUiElementFormsExtensions.FindFormsControl<CheckBox>(this.Visual,"VSyncCheckbox");
        MultisamplingCheckbox = global::Gum.Forms.GraphicalUiElementFormsExtensions.FindFormsControl<CheckBox>(this.Visual,"MultisamplingCheckbox");
        MuteCheckbox = global::Gum.Forms.GraphicalUiElementFormsExtensions.FindFormsControl<CheckBox>(this.Visual,"MuteCheckbox");
        WidthLabel = global::Gum.Forms.GraphicalUiElementFormsExtensions.FindFormsControl<Label>(this.Visual,"WidthLabel");
        WidthBox = global::Gum.Forms.GraphicalUiElementFormsExtensions.FindFormsControl<TextBox>(this.Visual,"WidthBox");
        HeightLabel = global::Gum.Forms.GraphicalUiElementFormsExtensions.FindFormsControl<Label>(this.Visual,"HeightLabel");
        HeightBox = global::Gum.Forms.GraphicalUiElementFormsExtensions.FindFormsControl<TextBox>(this.Visual,"HeightBox");
        FontSizeLabel = global::Gum.Forms.GraphicalUiElementFormsExtensions.FindFormsControl<Label>(this.Visual,"FontSizeLabel");
        FontSizeSlider = global::Gum.Forms.GraphicalUiElementFormsExtensions.FindFormsControl<Slider>(this.Visual,"FontSizeSlider");
        ZoomLabel = global::Gum.Forms.GraphicalUiElementFormsExtensions.FindFormsControl<Label>(this.Visual,"ZoomLabel");
        ZoomSlider = global::Gum.Forms.GraphicalUiElementFormsExtensions.FindFormsControl<Slider>(this.Visual,"ZoomSlider");
        HudWidthLabel = global::Gum.Forms.GraphicalUiElementFormsExtensions.FindFormsControl<Label>(this.Visual,"HudWidthLabel");
        HudWidthSlider = global::Gum.Forms.GraphicalUiElementFormsExtensions.FindFormsControl<Slider>(this.Visual,"HudWidthSlider");
        MasterVolumeLabel = global::Gum.Forms.GraphicalUiElementFormsExtensions.FindFormsControl<Label>(this.Visual,"MasterVolumeLabel");
        MasterVolumeSlider = global::Gum.Forms.GraphicalUiElementFormsExtensions.FindFormsControl<Slider>(this.Visual,"MasterVolumeSlider");
        MusicLabel = global::Gum.Forms.GraphicalUiElementFormsExtensions.FindFormsControl<Label>(this.Visual,"MusicLabel");
        MusicSlider = global::Gum.Forms.GraphicalUiElementFormsExtensions.FindFormsControl<Slider>(this.Visual,"MusicSlider");
        SFXLabel = global::Gum.Forms.GraphicalUiElementFormsExtensions.FindFormsControl<Label>(this.Visual,"SFXLabel");
        SFXSlider = global::Gum.Forms.GraphicalUiElementFormsExtensions.FindFormsControl<Slider>(this.Visual,"SFXSlider");
        CustomInitialize();
    }
    //Not assigning variables because Object Instantiation Type is set to By Name rather than Fully In Code
    partial void CustomInitialize();
}

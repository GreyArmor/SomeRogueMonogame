//Code for MainScreen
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
partial class MainScreen : global::Gum.Forms.Controls.FrameworkElement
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
            var element = ObjectFinder.Self.GetElementSave("MainScreen") ?? throw new global::System.InvalidOperationException("Could not find an element named MainScreen - did you forget to load a Gum project?");
            element.SetGraphicalUiElement(visual, global::RenderingLibrary.SystemManagers.Default);
            if(createForms) visual.FormsControlAsObject = new MainScreen(visual);
            visual.Width = 0;
            visual.WidthUnits = global::Gum.DataTypes.DimensionUnitType.RelativeToParent;
            visual.Height = 0;
            visual.HeightUnits = global::Gum.DataTypes.DimensionUnitType.RelativeToParent;
            visual.HasEvents = false;
            return visual;
        });
        global::Gum.Forms.Controls.FrameworkElement.DefaultFormsTemplates[typeof(MainScreen)] = template;
        ElementSaveExtensions.RegisterGueInstantiation("MainScreen", () => 
        {
            var gue = template.CreateContent(null, true) as InteractiveGue;
            return gue;
        });
    }
    public ContainerRuntime ContainerInstance { get; protected set; }
    public Button NewGameButton { get; protected set; }
    public Button LoadGameButton { get; protected set; }
    public Button WorldGenButton { get; protected set; }
    public Button OptionsButton { get; protected set; }
    public Button EditorsButton { get; protected set; }
    public Button ExitButton { get; protected set; }
    public Button KeyBindingsButton { get; protected set; }

    public MainScreen(InteractiveGue visual) : base(visual)
    {
    }
    public MainScreen()
    {



    }
    protected override void ReactToVisualChanged()
    {
        base.ReactToVisualChanged();
        ContainerInstance = this.Visual?.GetGraphicalUiElementByName("ContainerInstance") as global::Gum.GueDeriving.ContainerRuntime;
        NewGameButton = global::Gum.Forms.GraphicalUiElementFormsExtensions.FindFormsControl<Button>(this.Visual,"NewGameButton");
        LoadGameButton = global::Gum.Forms.GraphicalUiElementFormsExtensions.FindFormsControl<Button>(this.Visual,"LoadGameButton");
        WorldGenButton = global::Gum.Forms.GraphicalUiElementFormsExtensions.FindFormsControl<Button>(this.Visual,"WorldGenButton");
        OptionsButton = global::Gum.Forms.GraphicalUiElementFormsExtensions.FindFormsControl<Button>(this.Visual,"OptionsButton");
        EditorsButton = global::Gum.Forms.GraphicalUiElementFormsExtensions.FindFormsControl<Button>(this.Visual,"EditorsButton");
        ExitButton = global::Gum.Forms.GraphicalUiElementFormsExtensions.FindFormsControl<Button>(this.Visual,"ExitButton");
        KeyBindingsButton = global::Gum.Forms.GraphicalUiElementFormsExtensions.FindFormsControl<Button>(this.Visual,"KeyBindingsButton");
        CustomInitialize();
    }
    //Not assigning variables because Object Instantiation Type is set to By Name rather than Fully In Code
    partial void CustomInitialize();
}

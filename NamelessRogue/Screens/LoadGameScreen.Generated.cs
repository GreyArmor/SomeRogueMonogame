//Code for LoadGameScreen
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
[global::Gum.DataTypes.GumElement("LoadGameScreen")]
partial class LoadGameScreen : global::Gum.Forms.Controls.FrameworkElement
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
            var element = ObjectFinder.Self.GetRequiredElementSave("LoadGameScreen");
            element.SetGraphicalUiElement(visual, global::RenderingLibrary.SystemManagers.Default);
            if(createForms) visual.FormsControlAsObject = new LoadGameScreen(visual);
            visual.Width = 0;
            visual.WidthUnits = global::Gum.DataTypes.DimensionUnitType.RelativeToParent;
            visual.Height = 0;
            visual.HeightUnits = global::Gum.DataTypes.DimensionUnitType.RelativeToParent;
            visual.HasEvents = false;
            return visual;
        });
        global::Gum.Forms.Controls.FrameworkElement.DefaultFormsTemplates[typeof(LoadGameScreen)] = template;
        ElementSaveExtensions.RegisterGueInstantiation("LoadGameScreen", () => 
        {
            var gue = template.CreateContent(null, true) as InteractiveGue;
            return gue;
        });
    }
    public Label TitleLabel { get; protected set; }
    public ListBox SaveList { get; protected set; }
    public Button LoadButton { get; protected set; }
    public Button DeleteButton { get; protected set; }
    public Button BackButton { get; protected set; }

    public LoadGameScreen(InteractiveGue visual) : base(visual)
    {
    }
    public LoadGameScreen()
    {



    }
    protected override void ReactToVisualChanged()
    {
        base.ReactToVisualChanged();
        TitleLabel = global::Gum.Forms.GraphicalUiElementFormsExtensions.FindFormsControl<Label>(this.Visual,"TitleLabel");
        SaveList = global::Gum.Forms.GraphicalUiElementFormsExtensions.FindFormsControl<ListBox>(this.Visual,"SaveList");
        LoadButton = global::Gum.Forms.GraphicalUiElementFormsExtensions.FindFormsControl<Button>(this.Visual,"LoadButton");
        DeleteButton = global::Gum.Forms.GraphicalUiElementFormsExtensions.FindFormsControl<Button>(this.Visual,"DeleteButton");
        BackButton = global::Gum.Forms.GraphicalUiElementFormsExtensions.FindFormsControl<Button>(this.Visual,"BackButton");
        CustomInitialize();
    }
    //Not assigning variables because Object Instantiation Type is set to By Name rather than Fully In Code
    partial void CustomInitialize();
}

using DemoApp.Controllers.Screens;
using DemoApp.Views.Base;

namespace DemoApp.Views.Screens;

/// <summary>
/// The sign-in form: two fields, the refusal on the password field, and the two accounts a press fills in. The page is the
/// application's sign-in view, so a route that refuses an anonymous session lands here with the way back.
/// </summary>
internal sealed class SignInView : DemoScreenView, IUIViewDefinition
{
    private const string FormId = "sign-in";

    public static string ViewKey => "demo.screens.sign-in";

    protected override string ComponentRoute => "/screens/sign-in";
    protected override string Header => "demo.screens.sign-in.header";
    protected override string HeaderDescription => "demo.screens.sign-in.description";

    protected override IVisualComponent CreateScreen()
        => UICard.Centered(CreateCard()).SetPlacement(1, 1, 24, 1);

    private static CardComponent CreateCard()
        => UICard.Create("Sign in", null, UILayout.Stack(16,
            UIText.Note().BindDescription<SignInController>(static x => x.ReasonLine),
            // Filled: two fields on a neat centred card, which frames them; the line is for long forms that stack.
            new TextInputComponent()
                .SetTitle("User name")
                .SetAppearance(UIInputAppearance.Filled)
                .SetAutocomplete(UIAutocomplete.Username)
                .SetFormId(FormId)
                .BindValue<SignInController>(static x => x.UserName)
                .Required("A user name is required.", UIValidationTrigger.Submit),
            new TextInputComponent()
                .SetTitle("Password")
                .SetType(UITextInputType.Password)
                .SetAppearance(UIInputAppearance.Filled)
                .SetAutocomplete(UIAutocomplete.CurrentPassword)
                .SetFormId(FormId)
                .BindValue<SignInController>(static x => x.Password)
                .BindValidation<SignInController>(static x => x.Notice)
                .Required("A password is required.", UIValidationTrigger.Submit),
            UIButtons.Toolbar(
                UIButtons.Ghost("Use Robin, an admin", DemoIcons.Outline(DemoIcons.Shield)).OnClick(nameof(SignInController.UseAdmin)),
                UIButtons.Ghost("Use Mika, a viewer", DemoIcons.Outline(DemoIcons.User)).OnClick(nameof(SignInController.UseViewer))
            ),
            UIButtons.Primary("Sign in")
                .SetHorizontalAlignment(UIAlignment.Stretch)
                .OnSubmitShowingLoading(FormId, nameof(SignInController.SignInAsync)),
            UIPage.Fold("Demo accounts & RBAC capabilities", false,
                UIDetails.List(
                    ("robin (admin)", "reports.view, reports.export · opens /screens/admin"),
                    ("mika (viewer)", "reports.view · export refused · /screens/admin redirects to Forbidden")
                )
            )
        ), DemoIcons.Outline(DemoIcons.Lock));
}

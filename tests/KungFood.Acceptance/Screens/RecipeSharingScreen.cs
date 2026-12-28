using System.Text.RegularExpressions;
using KungFood.Acceptance.Support;
using Microsoft.Playwright;
using static Microsoft.Playwright.Assertions;

namespace KungFood.Acceptance.Screens;

public sealed class RecipeSharingScreen(Device device)
{
    private ILocator Main => device.Page.GetByRole(AriaRole.Main);

    private ILocator Dialog => device.Page.GetByRole(AriaRole.Dialog);

    public async Task<string> TurnOnThePublicPageAsync()
    {
        await Expect(Main.Locator("[data-recipe-actions]")).ToBeVisibleAsync();
        var button = Main.Locator("[data-recipe-share]");
        if (await button.IsVisibleAsync())
            await button.ClickAsync();
        else
            await MoreMenu.ChooseAsync(device, Main, "More for this recipe", "Share");

        await Dialog.GetByRole(AriaRole.Checkbox, new() { Name = "Public page" }).ClickAsync();
        var link = Dialog.Locator("[data-public-page-link]");
        await Expect(link).ToHaveValueAsync(new Regex("/r/[A-Za-z0-9_-]{43}$"));
        return await link.InputValueAsync();
    }
}

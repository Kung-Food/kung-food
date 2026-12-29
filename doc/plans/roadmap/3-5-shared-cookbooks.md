# Shared cookbooks

Phase 3, item 5. [Epic 27](https://github.com/Kung-Food/kung-food/issues/27). Roles, share links, save-a-copy with attribution.

## Built

- Any member of the household that has a cookbook makes a link that works once, for 7 days, and lists and ends who reads it ([ADR 0094](../../decisions/0094-sharing-a-cookbook-with-a-household.md), issue 364).
- Another household adds the cookbook from `/cookbooks/join#<token>`, reads it and its recipes as they are now, and can remove it, online only ([ADR 0094](../../decisions/0094-sharing-a-cookbook-with-a-household.md)).
- It reads them without cook log, tags, versions or how they came in; foods are marked for the reading household's eaters ([ADR 0094](../../decisions/0094-sharing-a-cookbook-with-a-household.md)).
- A share has a role, chosen when the link is made and changed later by the household that has the cookbook ([ADR 0095](../../decisions/0095-editing-a-shared-cookbook.md), issue 366).
- A household with the role Edit changes the cookbook's recipes, saved as the recipe's next version by the person who made it, tags and photo kept ([ADR 0095](../../decisions/0095-editing-a-shared-cookbook.md)).
- It also changes their order and takes a recipe out of the cookbook ([ADR 0095](../../decisions/0095-editing-a-shared-cookbook.md)).
- The role Comment, between Read and Edit: it and the household that has the cookbook comment on a recipe in it, and so does Edit ([ADR 0098](../../decisions/0098-comments-on-a-shared-recipe.md), issue 372).
- Comments are plain text up to 1000 characters, oldest first, online only, in a side panel on the shared recipe and under the household's own ([ADR 0098](../../decisions/0098-comments-on-a-shared-recipe.md)).
- A comment belongs to the recipe in one cookbook; its writer, or any member of the household that has the cookbook, deletes it ([ADR 0098](../../decisions/0098-comments-on-a-shared-recipe.md)).
- Taking the recipe out hides its comments, and ending a share keeps them ([ADR 0098](../../decisions/0098-comments-on-a-shared-recipe.md)).
- Any member of a household that has the share saves a copy of a shared recipe as a new recipe of its own ([ADR 0096](../../decisions/0096-saving-a-copy-of-a-shared-recipe.md), issue 368).
- The copy starts at version 1, with no tags, cook log or earlier versions, in no cookbook ([ADR 0096](../../decisions/0096-saving-a-copy-of-a-shared-recipe.md)).
- Its photo is made from the largest WebP size of the original's, never from the uploaded file ([ADR 0096](../../decisions/0096-saving-a-copy-of-a-shared-recipe.md)).
- It names the other household and links to the original, which stays when the original goes, and the export and restore carry it ([ADR 0096](../../decisions/0096-saving-a-copy-of-a-shared-recipe.md)).
- Any member turns on a public page for a cookbook, one link `/c/<token>` that anyone opens with no account and no script ([ADR 0097](../../decisions/0097-a-public-page-for-a-cookbook.md), issue 370).
- It shows the recipes with their photos, notes and source address, without tags, cook log, versions, how they came in or the household's name ([ADR 0097](../../decisions/0097-a-public-page-for-a-cookbook.md)).
- It has link previews and the recipe's schema.org JSON-LD ([ADR 0097](../../decisions/0097-a-public-page-for-a-cookbook.md)).
- Turning it off deletes the link at once, and the link is not in the export ([ADR 0097](../../decisions/0097-a-public-page-for-a-cookbook.md)).
- Any member turns on a public page for one recipe from Share on its page, one link `/r/<token>` that opens the recipe page of a public cookbook with no cookbook named ([ADR 0220](../../decisions/0220-a-public-link-for-one-recipe.md), issue 650).
- Turning it off or deleting the recipe deletes that link ([ADR 0220](../../decisions/0220-a-public-link-for-one-recipe.md)).
- What's new (first called Activity), on a cookbook that another household has or reads, opens the newest 50 entries, online only ([ADR 0099](../../decisions/0099-activity-of-a-shared-cookbook.md), issue 374).
- An entry is a recipe added, changed or commented on, with who, from which household and when, and the comment's text, read from what is kept ([ADR 0099](../../decisions/0099-activity-of-a-shared-cookbook.md)).
- A household that reads sees what happened since it accepted; each person's own mark makes entries of another household new or not ([ADR 0099](../../decisions/0099-activity-of-a-shared-cookbook.md)).
- The count shows on the cookbook's tile, on Cookbooks in the side bar, on Recipes in the phone's bottom bar and as a line on the phone's recipe list ([ADR 0099](../../decisions/0099-activity-of-a-shared-cookbook.md)).
- The list of a shared cookbook says that the household already has a copy, and the join page lets an account with several households choose one ([ADR 0188](../../decisions/0188-a-shared-cookbook-in-the-apps-look.md), issue 587).

## Not built

- Public page: an expiry date, choosing what is shown, how often it was read, or saving a copy from the page.
- Copying: a whole cookbook, or choosing a cookbook or tags while copying.
- Copying: telling the household that has the recipe.
- Copying: bringing later changes into the copy, or proposing a change back.
- Adding a recipe to a shared cookbook.
- Comments: replies, and editing a comment.
- Cooking, planning, shopping or pantry marks from a shared recipe.
- Shared cookbooks in the side bar, search, MCP tools and the export.
- Live updates, and reading offline.
- Showing what a link is for before it is accepted.
- What's new: cooked and rated entries.
- What's new: an entry for a recipe taken out, a new order, a rename or a share.
- What's new: push or email notices, and turning notices off.
- What's new: paging or filters.
- What's new: a link to one comment; an entry about a comment on a shared recipe opens the recipe with its comments open.
- What's new on the public page, in the export, offline or over MCP.

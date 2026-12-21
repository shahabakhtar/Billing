# Front end

These rules apply to the Vue admin front end, in addition to the root `CLAUDE.md`.

## Detail tabs

A tab on a record page is its own route and its own page. Do not switch tabs with `v-if` / `v-else-if` or a `?tab=` query.

- The record page is the layout: header, status, tab links, and `<RouterView />`.
- Tab pages live in `views/<area>/<module>/detail/tabs/`.
- Each tab has a path under the record, for example `/admin/organizations/:id/applications`.
- `/admin/organizations/:id` opens the overview tab.
- An old `?tab=` link redirects to that tab's path.
- Changing tabs keeps the record page mounted. Load the organization once, and only swap the section under the tabs.

## Testing


- Every component and page has a spec file next to it (`Thing.vue` → `Thing.spec.ts`), using Vitest and Vue Test Utils.
- Write the failing spec first. Run it. See it fail.
- After a feature works, break the code on purpose and confirm a spec fails. Then restore the code.
- Mock the service functions in `services/` (`vi.mock('@/services/...')`), never `api/client.ts` or axios.
- A value used inside a `vi.mock` factory, such as a `toast` mock, must be created with `vi.hoisted`.
- Find elements by `data-test` attributes, not by CSS classes or text positions.
- Cover what the user sees and does:
  - what is shown for each state (loading, empty, error, each status)
  - what is hidden without the permission
  - what is disabled and why
  - what a click sends
  - where an error appears: on its field, as a toast, or on the page
- Run Vitest from the lowercase drive path (`c:/Shahab/...`). With `C:/`, every spec fails with "reading 'config'".
- `vue-tsc --noEmit -p tsconfig.app.json` must pass before a task is finished.

## Action Buttons & Overflow Menu Rule

**Rule: Never display more than 2 action buttons directly in the same action area.**

Whenever a page, card, table row, detail view, or section has more than 2 action buttons:

1. Display the 2 most important/frequently used actions as visible buttons.
2. Move all remaining actions into a **three-dot overflow menu**.
3. Clicking the three-dot button must open a popup/dropdown menu containing the remaining actions.
4. Each menu item must have:
   - A clear action label, as text only (no icons), like the organization page menu.
   - Consistent spacing and hover states.
5. Destructive actions (Delete, Cancel, Remove, etc.) should be visually distinguished and placed separately where appropriate.
6. Respect existing permission rules. Do not show actions the current user is not authorized to perform.
7. The popup must close after an action is selected or when the user clicks outside it.
8. Ensure the menu works properly in both light and dark themes and on responsive screen sizes.

### Design Consistency

- Use the existing shadcn-vue DropdownMenu components.
- Use the `Ellipsis` icon from `@lucide/vue` (three horizontal dots; `MoreHorizontal` is its older name) consistently.
- Keep the menu aligned with the action buttons.
- Avoid introducing custom dropdown implementations when an existing shared component is available.

### Popup look

Every action popup looks like the organization page menu (`OrganizationView.vue`):

- `<DropdownMenuContent align="end" class="min-w-[220px]">`, with no extra classes on the content or the items.
- Text-only items, using the shared item spacing and hover.
- An action the user may do but cannot do right now stays in the menu, disabled, with the reason as a grey line under the label:

  ```vue
  <DropdownMenuItem :disabled="!organization.nextInvoice" data-test="record-payment" @select="...">
    <span class="flex flex-col"><span>Record payment</span><span v-if="!organization.nextInvoice" class="text-xs text-muted-foreground">Nothing is owed</span></span>
  </DropdownMenuItem>
  ```
- Group related items, and put a `<DropdownMenuSeparator />` between groups.
- Destructive items use `variant="destructive"`, never a `text-destructive` class, and sit together in the last group, below a separator.
- A note that is not an action is a `<p class="px-1.5 py-1 text-xs text-muted-foreground">`.
- Run actions with `@select`, so the menu closes after the action.

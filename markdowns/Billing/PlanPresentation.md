# Plan presentation

A plan presentation is the layout of the plan card. It does not store the price or the quota numbers. The card reads those from the plan version.

One `BillingPlanVersion` can have several presentations. Each presentation belongs to one application, such as Suite360 or TimeLinks. `SortOrder` decides which card is shown first.

```text
BillingPlanVersion
   └── BillingPlanPresentation          one per application
         └── BillingPlanPresentationSection
               └── BillingPlanPresentationItem
                     └── Children       items inside a group
```

These classes are not database tables yet.

## Presentation

`BillingPlanPresentation` is the card.

| Field | Meaning |
|---|---|
| `BillingPlanVersionId` | The published edition this card belongs to |
| `ApplicationId` | The application this card describes |
| `Title` | Card title, such as Business Bundle |
| `Description` | The line under the title |
| `SortOrder` | Order among cards on the same version |
| `SchemaVersion` | Shape of the `Configuration` JSON. Starts at 1 |
| `RowVersion` | Stops two editors saving over each other |

## Section

A section is one band on the card. `LayoutType` places its items.

| Layout | Use |
|---|---|
| `Vertical` | Items stacked. Default |
| `Horizontal` | Items in one row |
| `Grid` | Quota tiles, such as Users, Storage, and Projects |
| `TwoColumn` | Two feature groups side by side |
| `Card` | One boxed band |

`Title` and `Description` are the band heading. `Configuration` is JSON for editor settings that are not columns. `IsVisible` hides the band without deleting it. Items are ordered by `SortOrder`.

## Item

An item is one block inside a section, or inside another item.

| Field | Meaning |
|---|---|
| `ContentType` | Which block to draw |
| `Title` | Label on the block |
| `Description` | Supporting line |
| `ApplicationFeatureId` | Set when the block represents a real feature |
| `ParentItemId` | Set when this item sits inside a group. The navigation is `Parent` |
| `Configuration` | JSON for that content type |
| `IsHighlighted` | Drawn as the emphasized band |
| `IsVisible` | Hidden without deleting the block |

`Children` are the items whose `ParentItemId` is this item. A feature group uses that list for the checkmarks inside the group. Those children are not stuffed into `Configuration`.

### Content types

| Range | Types | What they draw |
|---|---|---|
| 1 | `Heading`, `Text`, `BulletList`, `Divider`, `Icon` | Plain text and separators |
| 20 | `Badge`, `Highlight`, `Callout`, `PromoBanner`, `Image` | Marketing |
| 40 | `Feature`, `FeatureList`, `FeatureGroup`, `FeatureComparison`, `IncludedIndicator` | Features on the application |
| 60 | `Statistic`, `Quota`, `UsageLimit`, `UsersIncluded`, `StorageLimit` | Numbers |

## Where the numbers come from

The presentation stores the label and the position. The value comes from the plan version.

| On the card | Source |
|---|---|
| `$49/month` | `BillingPlanPrice` for the selected interval. Not a presentation item |
| `25 Users` | `BillingPlanFeature.Quantity` for the same `ApplicationFeatureId` on this version. `ApplicationFeature.UnitLabel` is the unit, such as `Users` or `GB` |
| `Unlimited` | The matching plan feature is enabled and `Quantity` is empty |
| Checkmark on Projects | `BillingPlanFeature.IsEnabled` for that application feature |
| Start Free Trial | A `PromoBanner` item. Trial length is `BillingPlanVersion.TrialDays` |

The match is the same version and the same `ApplicationFeatureId`. The item does not copy the quantity. A later change to the plan feature changes the number on the card.

## Example card

Business Bundle for Suite360:

| Band | Layout | Items |
|---|---|---|
| Header | `Horizontal` | `Badge` Suite360, `Badge` Most Popular |
| Title | `Vertical` | `Heading` Professional Plan |
| What's included | `Grid` | `UsersIncluded`, `StorageLimit`, `Quota` |
| Feature groups | `TwoColumn` | Two `FeatureGroup` items. Each group has `Feature` children |
| Callout | `Card` | `Highlight` Advanced Business Reporting, `IsHighlighted` |
| List | `Vertical` | `FeatureList` |
| Action | `Vertical` | `PromoBanner` Start Free Trial |

## Where the code sits

| Piece | Path |
|---|---|
| Presentation | `Backend/Core/Domain/Entities/Billing/Presentation/BillingPlanPresentation.cs` |
| Section and layout | `Backend/Core/Domain/Entities/Billing/Presentation/BillingPlanPresentationSection.cs` |
| Item and content type | `Backend/Core/Domain/Entities/Billing/Presentation/BillingPlanPresentationItem.cs` |
| Plan feature quantity | `Backend/Core/Domain/Entities/Billing/Plans/BillingPlanFeature.cs` |
| Feature name and unit | `Backend/Core/Domain/Entities/ApplicationFeature.cs` |
| Version link | `BillingPlanVersion.Presentations` |

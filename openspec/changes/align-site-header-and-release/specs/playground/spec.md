## MODIFIED Requirements

### Requirement: Two modes
The playground SHALL have a Code mode and a Visual mode, switched in a bar above the Visual mode's tabs or the Code
mode, next to the button that copies a link to what is shown. The Visual mode SHALL have the tabs Diff, Patch, Merge
and Review. Opening the playground without parameters SHALL show the Visual mode's Diff tab with its sample. When the
Code mode needs assemblies that are not yet loaded, the page SHALL say what is loading.

#### Scenario: Switch modes
- **WHEN** the reader switches from the Code mode to the Visual mode and back
- **THEN** the code they edited is still in the editor

## ADDED Requirements

### Requirement: Site header
The playground SHALL show the documentation site's header: the same brand, tabs, project links, search and theme
toggle as the documentation pages, with the Playground tab marked as current. The header SHALL come from the site's
navigation (`docs/site.json`), so a change to the site's tabs reaches the playground without a change to the
playground. The site build SHALL fail when a published playground has no place for the header.

#### Scenario: Same menu as the documentation
- **WHEN** the site is built with the playground published under `playground/`
- **THEN** the playground's header lists the tabs of `docs/site.json` in their order, links them to the same pages as a documentation page does, and marks the Playground tab as current
- **AND** it has the GitHub and NuGet links, the search and the theme toggle of a documentation page

#### Scenario: A new tab
- **WHEN** a tab is added to `docs/site.json` and the site is built again
- **THEN** the playground shows the new tab, with no change to the playground

#### Scenario: Search and theme in the playground
- **WHEN** the reader presses `/` or chooses the theme toggle in the playground
- **THEN** the site's search opens, or the theme switches and is remembered for the documentation pages too

#### Scenario: No place for the header
- **WHEN** the published playground's page has no header block
- **THEN** the site build fails naming `playground/index.html`

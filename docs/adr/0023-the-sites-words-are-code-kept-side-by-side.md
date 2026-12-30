# The site's words are code, kept side by side in one place

The site is to speak Ukrainian as well as English, changed by the reader at any moment and with
nothing lost: an open menu stays open, a half-typed form stays typed (#308). Until now its English
was written wherever it was shown, in some ninety components and twenty services.

Ukrainian is not English with other words in it. A count has three forms, a month and a status
change with the sentence round them, and what a text is given has to be the number or the status,
not an English phrase already made of it.

## Decision

**Every text the site says is a member of a class in `ReadingTracker.Web/Words`, read each time it is
drawn, and both languages stand in that one member.**

- One static class for each part of the site (`ShelfWords`, `LogWords`, …). A text is a property; a
  text with something in it is a function of the amount, the unit, the status or the title.
- The member is `Say("Log reading", "Записати читання")`: one with a language missing does not compile.
- Ukrainian's forms beside a number, after "з" and after a verb are `Noun`'s (`Words/Ukrainian.cs`), and
  a word that stands beside a figure on the page is given that figure.
- Days, months and numbers are `Dates` and `Figures`, by cultures built in code. The .NET culture of the
  app is always the invariant one: a comma in a style or a drawing's path would break it, and a date
  nobody thought of would come out in the browser's language.
- The language is what the reader picked in this browser, or else the first of the browser's own that is
  Ukrainian or English, or English. `index.html` works it out before the first paint, and the app takes
  it from `<html lang>` (`ChosenLanguage`).
- A text is never kept. What has to be remembered is what to say, as a `Func<string>` or the problem
  itself, so that it is said in the language of the moment.
- A sentence with one part set apart, a link or a name in bold, is a `Phrase`, drawn by `Marked`:
  where that part falls is the language's affair, not the page's.
- Every component is a `SpokenComponent` (`_Imports.razor`). `Spoken.Switch` changes the language and
  has each one draw itself again where it stands, all in one go. A parent drawn again may hand a child
  the parameters it already has, as it may at any time, so `OnParametersSet` fetches nothing and puts
  no form back for those.
- The words the scripts write themselves are in `wwwroot/js/words.js`.
- `tools/check-web.sh` fails on words written on a screen anywhere else, and on a text in `Words/` with
  only one of the two languages (`tools/web-words.pl`).

## Considered Options

**`.resx` files and `IStringLocalizer`**, the framework's own way, were rejected. A text is found by a
string key, so one missing in a language shows on the page rather than in the build; plural forms and
cases need code beside the file anyway; and in Blazor WebAssembly the other language is a satellite
assembly, chosen when the app starts, where changing it means loading the page again.

**.NET's own Ukrainian culture** is not in the date data Blazor downloads for an English app. The file
that has it is twice the size, for everybody, and changing culture means loading the page again.

**The language as a cascading value, or a key on the router**, would also draw everything again. The
first reaches only a component that asks for the value, which one can forget to; the second builds
the page anew.

**An event each component subscribes to** needs each one to unsubscribe as it goes, and one that
forgets is kept for good. `Spoken` holds components weakly instead.

## Consequences

- Both languages are downloaded by everybody. The words are a few tens of kilobytes before they are
  compressed, far less than one jacket at full size.
- A new text costs a line in `Words/` and its name on the page. The check says so to whoever forgets,
  but it is a reader of text and not a compiler: a single lowercase word in C# gets past it.
- What the server says in words of its own, a refusal's reasons, is still shown as it comes, in
  English, until it sends a code to be said here.

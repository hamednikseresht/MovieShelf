using MovieShelf.Core;
using Xunit;

namespace MovieShelf.Core.Tests;

public class TitleScriptTests
{
    [Theory]
    [InlineData("Persian", "مخمصه", true)]
    [InlineData("farsi", "Heat", false)]      // handed back untranslated
    [InlineData("Persian", "1917", true)]     // nothing to translate
    [InlineData("Persian", "", false)]
    [InlineData("German", "Heat", true)]      // a Latin-script language may keep the title
    [InlineData("Russian", "Схватка", true)]
    [InlineData("Japanese", "Heat", false)]
    public void An_answer_in_the_wrong_script_is_not_a_translation(string lang, string title, bool ok) => Assert.Equal(ok, Library.IsTitleIn(lang, title));
}

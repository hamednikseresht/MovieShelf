using MovieShelf.Core;
using Xunit;

namespace MovieShelf.Core.Tests;

/// <summary>The "Persian" row, the grid and the export show the AI translation when there is no other Persian title.</summary>
public sealed class PersianTitleTests
{
    static Movie La(string? own = null, string? ai = null)
    {
        var m = new Movie { Title = "La ronde", FaTitle = own };
        if (ai != null) m.TrTitles["Persian"] = ai;
        return m;
    }

    [Fact]
    public void The_ai_translation_is_the_persian_title_when_there_is_no_other() =>
        Assert.Equal("چرخ و فلک", La(ai: "چرخ و فلک").PersianTitle);

    [Fact]
    public void Your_own_or_reviewed_title_wins_over_the_ai_one() =>
        Assert.Equal("دایره", La(own: "دایره", ai: "چرخ و فلک").PersianTitle);

    [Fact]
    public void An_answer_in_latin_letters_is_not_a_persian_title()
    {
        Assert.Null(La(ai: "La ronde").PersianTitle);
        Assert.Equal("La ronde", La(ai: "La ronde").TitleIn("Persian"));
    }

    [Fact]
    public void Titles_shown_in_persian_follow_the_same_rule()
    {
        Assert.Equal("چرخ و فلک", La(ai: "چرخ و فلک").TitleIn("Persian"));
        Assert.Equal("La ronde", La().TitleIn("Persian"));
    }
}

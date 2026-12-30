#!/usr/bin/env perl
# Words written on a screen rather than in src/ReadingTracker.Web/Words, where every text the site
# says has its home (ADR-0023). Run by tools/check-web.sh, on the files it is given. It reads a
# .razor as markup and C# by turns, and reports:
#
#   - text between tags, and text in an attribute somebody reads or hears;
#   - a C# string that reads as words: two words together, a capitalised word, or a word and its plural.
#
# And in Words/ itself, a text with only one of the site's two languages: a string that is in no
# Say(english, ukrainian), or one whose Ukrainian is missing, or English, or the same as its English.
#
# What only looks like words is listed below: a value the API speaks, a key's name, a file whose
# strings are data. A string in a class or a style, and in what is thrown for a developer, is no text.
use strict;
use warnings;
use utf8;
use open qw(:std :encoding(UTF-8));

# Files with nothing a reader reads in the site's own voice, and why.
my %exempt = (
    'Layout/DevSignInForm.razor'     => 'a developer reads it, never a reader',
    'Components/Jackets.cs'          => 'books and their authors',
    'Components/WelcomeSamples.cs'   => 'books, their authors and a line of one',
    'Pages/Sayings.cs'               => 'published words, each in its own language',
    'Program.cs'                     => 'it draws nothing',
    'Services/DevAuthenticationStateProvider.cs' => 'a developer reads it, never a reader',
    'Services/Genre.cs'              => 'keys, and the categories of a catalog in English; GenreWords says them',
    'Services/GoodreadsCsv.cs'       => 'the columns of a file',
    'Services/LibraryExport.cs'      => 'the columns of files, and the names of the sites they are from',
    'Words/Ukrainian.cs'             => 'the forms of Ukrainian words, which English has no use for',
    'Words/Dates.cs'                 => 'the days and months of a Ukrainian calendar',
    'Words/GenreWords.cs'            => 'a table from the genres, whose keys are English; UkrainianTests has each of them',
);

# Names, said the same in every language.
my %name = map { $_ => 1 } ('ReadingTracker', 'ISBN', 'Google Books', 'Open Library', 'Goodreads', 'StoryGraph', 'Hardcover', 'English', 'Українська');

# For a developer, and in English on purpose.
my $for_developers = qr/^\s*public static string (?:Dev|SwitchedOff) =>[^;]*;/m;

# What C# compares and never says: values of the API, keys and events. Between tags they are words.
my %key = map { $_ => 1 } (
    qw(WantToRead Reading Finished OnHold Dropped Pages Percentage Device Reader),
    qw(Escape Enter ArrowLeft ArrowRight ArrowUp ArrowDown),
    qw(Bearer Gateway),
);

# Attributes somebody reads or hears, and the parameters of our components that become one.
my $readable = qr/^(?:aria-label|aria-valuetext|aria-description|title|placeholder|alt|data-tip|
    Title|Label|Named|Under|Heading|Question|Words|\w+Words|\w+Label)$/x;

my $void = qr/^(?:area|base|br|col|embed|hr|img|input|link|meta|source|track|wbr)$/;

my ($file, $s, $failed);

# In Words/, what the strings of an argument of Say come to, instead of a report of each.
my $collected;
my $in_words = 0;
my %seen;

sub report {
    my ($at, $what) = @_;
    my $line = 1 + (substr($s, 0, $at) =~ tr/\n//);
    $what =~ s/\s+/ /g;
    $what =~ s/^ | $//g;
    return if $seen{"$file:$line:$what"}++;
    print STDERR "$file:$line: $what\n";
    $failed = 1;
}

sub is_words {
    my ($text) = @_;
    return 0 if $key{$text} || $name{$text};
    $text =~ s/\b(?:ReadingTracker|ISBN)\b//g;
    return 0 if $text =~ m{^[dMyHhmsf0#:.,/ '-]+$};      # the shape of a date or a number
    return 0 if $text =~ m{^(?:--|\.|/|https?:|[\w-]+:)\S};  # a style, a path, an address
    return 0 if $text =~ /^\w+(?:\.\w+)+$/;                 # a name in code
    return 1 if $text =~ /(?:^|[^\w-])\p{Lu}\p{Ll}+(?:[^\w-]|$)/ && $text !~ m{[/=_]};
    return 1 if $text =~ /(?:\p{L}{2,}[,.;:]?|\bA) (?:\p{L}+)(?:[ ,.?!…)]|$)/ && $text !~ /(?:--|__|=)/;
    return 1 if $text =~ /\p{L} ?[…“”]|[“”] ?\p{L}/;
    return 1 if $text =~ /\{\} \p{Ll}{2,}|\p{Ll}{2,} \{\}/ && $text !~ /(?:--|__|=|\()/;
    return 0;
}

# From an opening quote to past the closing one. An interpolated string's holes are C# of their own.
sub string {
    my ($quiet) = @_;
    my $at = pos $s;
    $s =~ /\G([\$\@]*)("+)/gc or die "$file: no string at $at";
    my ($marks, $quotes) = ($1, $2);
    my ($holes, $verbatim) = ($marks =~ /\$/, $marks =~ /\@/);
    my $text = '';
    if (length $quotes == 2) {    # empty
        return;
    }
    if (length $quotes >= 3) {    # raw
        $s =~ /\G(.*?)\Q$quotes\E/gcs;
        return;
    }
    while (1) {
        if ($holes && $s =~ /\G(?:\{\{|\}\})/gc) { next }
        if ($holes && $s =~ /\G\{/gc) { code('}', $quiet); $text .= '{}'; next }
        if ($verbatim && $s =~ /\G""/gc) { next }
        if (!$verbatim && $s =~ /\G\\./gcs) { $text .= ' '; next }
        last if $s =~ /\G"/gc;
        $s =~ /\G(.)/gcs or last;
        $text .= $1;
    }
    if ($collected) { $$collected .= "$text "; return }
    report($at, "\"$text\"") if !$quiet && is_words($text);
}

# Past "Say(": its two arguments, up to the bracket that closes it.
sub said {
    my $at = pos $s;
    my @said;
    my $outer = $collected;
    while (1) {
        my ($words, $from) = ('', pos $s);
        $collected = \$words;
        my $by = code(',)', 0);
        push @said, [$words, substr($s, $from, pos($s) - $from)];
        last if !defined $by || $by eq ')';
    }
    $collected = $outer;
    $$outer .= join(' ', map { $_->[0] } @said) if $outer;
    my ($english, $ukrainian) = @said;
    return report($at, 'Say with ' . @said . ' texts') if @said != 2;
    report($at, "no Ukrainian: \"$english->[0]\"") if $english->[0] =~ /\p{L}/ && (
        $ukrainian->[0] =~ /\p{L}/ ? $ukrainian->[0] !~ /\p{Cyrillic}/ : $ukrainian->[1] !~ /\w\s*[.(]|\{/);
    report($at, "no English: \"$ukrainian->[0]\"") if $english->[0] =~ /\p{Cyrillic}/;
}

# C# up to the bracket that closes it, or to the end. Markup may begin where a statement may, or after an @.
sub code {
    my ($end, $quiet) = @_;
    my $before = '{';
    while (pos($s) < length $s) {
        next if $s =~ m{\G\s+}gc;
        return $1 if defined $end && $end eq ',)' && $s =~ m{\G([,)])}gc;
        if ($in_words && $s =~ m{\GSay(?:<[^()]*>)?\(}gc) { said(); $before = ')'; next }
        next if $s =~ m{\G//[^\n]*}gc;
        next if $s =~ m{\G/\*.*?\*/}gcs;
        if ($s =~ m{\G'(?:\\.[^']*|[^'\\])'}gc) { $before = "'"; next }
        if ($s =~ m{\G(?=[\$\@]*")}gc) { string($quiet); $before = '"'; next }
        if ($s =~ m{\G\@?(?=<[A-Za-z])}gc) {
            if (substr($s, pos($s) - 1, 1) eq '@' || $before =~ /^[{};:]$/) { element(); $before = '}'; next }
            $s =~ /\G</gc; $before = '<'; next;
        }
        # Where a statement may begin, an @ is Razor's: a block of its own, or something drawn.
        if ($before =~ /^[{};:]$/ && $s =~ m{\G\@(?=[\w(])}gc) { razor($quiet); $before = '}'; next }
        if ($s =~ m{\G\@:}gc) { $s =~ /\G([^\n]*)/gc; next }
        # What is thrown is for a developer, unless it is said to the reader too.
        if ($s =~ m{\Gthrow\b(?!\s+new\s+NotAnExport)}gc) { statement(); $before = ';'; next }
        if ($s =~ m{\G([\(\[\{])}gc) {
            my $close = { '(' => ')', '[' => ']', '{' => '}' }->{$1};
            code($close, $quiet); $before = $close; next;
        }
        if ($s =~ m{\G([\)\]\}])}gc) {
            return if defined $end && $1 eq $end;
            die "$file: a stray $1 at line " . (1 + (substr($s, 0, pos $s) =~ tr/\n//)) . "\n";
        }
        if ($s =~ m{\G\w+}gc) { $before = 'w'; next }
        $s =~ /\G(.)/gcs; $before = $1;
    }
}

# To the end of what is thrown: its semicolon, or the comma or bracket after it.
sub statement {
    while ($s !~ /\G(?=[;,\)\]\}])/gc && pos($s) < length $s) {
        next if $s =~ m{\G(?=[\$\@]*")}gc && (string(1), 1);
        next if $s =~ m{\G\(}gc && (code(')', 1), 1);
        next if $s =~ m{\G\[}gc && (code(']', 1), 1);
        $s =~ /\G./gcs;
    }
}

# After an @ in markup or in an attribute: an expression, a block, or a directive.
sub razor {
    my ($quiet) = @_;
    return if $s =~ /\G\@/gc;
    if ($s =~ /\G\(/gc) { code(')', $quiet); return }
    if ($s =~ /\G(?:code\b\s*)?\{/gc) { code('}', $quiet); return }
    if ($s =~ /\G(?:if|for|foreach|while|switch|using|lock)\s*\(/gc) {
        code(')', $quiet);
        block($quiet);
        return;
    }
    return if $s =~ /\G(?:page|using|inject|inherits|implements|attribute|namespace|typeparam|layout)\b[^\n]*/gc;
    # A name, and what is asked of it: @book.Title, @Icons.Of(x)?.Name, @days[0].
    if ($s =~ /\G\w+/gc) {
        while (1) {
            next if $s =~ /\G[?!]?\.(?=\w)\w+/gc;
            if ($s =~ /\G!?\(/gc) { code(')', $quiet); next }
            if ($s =~ /\G[?!]?\[/gc) { code(']', $quiet); next }
            last;
        }
    }
}

sub block {
    my ($quiet) = @_;
    $s =~ /\G\s*\{/gc or return;
    code('}', $quiet);
    while ($s =~ /\G\s*else\b/gc) {
        if ($s =~ /\G\s*if\s*\(/gc) { code(')', $quiet) }
        $s =~ /\G\s*\{/gc and code('}', $quiet);
    }
}

# One element and what is in it, from its <.
sub element {
    $s =~ /\G<([A-Za-z][\w.:-]*)/gc or die "$file: no element";
    my $name = $1;
    while (1) {
        $s =~ /\G\s+/gc;
        return if $s =~ m{\G/>}gc;
        last if $s =~ /\G>/gc;
        if ($s =~ /\G([\@\w:.-]+)/gc) {
            my $attribute = $1;
            next if $s !~ /\G\s*=\s*"/gc;
            value($attribute);
            next;
        }
        $s =~ /\G./gcs or return;
    }
    return if $name =~ $void;
    markup($name);
}

# An attribute's value, past its closing quote.
sub value {
    my ($attribute) = @_;
    my $at = pos $s;
    my $quiet = $attribute =~ /^(?:class|style|Class|id|d|YesKind|Step|data-(?!tip)[\w-]+)$/;
    my $text = '';
    while (1) {
        last if $s =~ /\G"/gc;
        if ($s =~ /\G\@/gc) { razor($quiet); $text .= '{}'; next }
        $s =~ /\G(.)/gcs or last;
        $text .= $1;
    }
    report($at, "$attribute=\"$text\"") if $attribute =~ $readable && !$name{$text} && $text =~ /\p{L}/;
}

# Text and elements, up to the tag that closes this one, or to the end.
sub markup {
    my ($name) = @_;
    my ($text, $at) = ('', pos $s);
    my $said = sub {
        (my $plain = $text) =~ s/&#?\w+;//g;
        $plain =~ s/^\s+|\s+$//g;
        report($at, $plain) if $plain =~ /\p{L}/ && !$name{$plain};
        $text = '';
    };
    while (pos($s) < length $s) {
        if (defined $name && $s =~ m{\G</\Q$name\E\s*>}gc) { $said->(); return }
        if ($s =~ /\G(?=<[A-Za-z])/gc) { $said->(); element(); next }
        if ($s =~ /\G\@/gc) { $said->(); razor(0); next }
        $at = pos $s if $text !~ /\S/;
        $text .= substr($s, pos $s, 1);
        pos($s)++;
    }
    $said->();
}

for (@ARGV) {
    $file = $_;
    next if grep { $file =~ m{\Q$_\E$} } keys %exempt;
    next if $file =~ m{/_Imports\.razor$};
    $in_words = $file =~ m{/Words/};
    open my $in, '<', $file or die "$file: $!";
    $s = do { local $/; <$in> };
    $s =~ s/^\x{FEFF}//;
    $s =~ s/$for_developers/(my $gone = $&) =~ s{[^\n]}{}g; $gone/gme if $in_words;
    if ($file =~ /\.razor$/) {
        my $blank = sub { (my $gone = $_[0]) =~ s/[^\n]//g; $gone };
        $s =~ s/(\@\*.*?\*\@|<!--.*?-->)/$blank->($1)/gse;
        pos($s) = 0;
        markup(undef);
    } else {
        pos($s) = 0;
        code(undef, 0);
    }
    pos($s) = 0;
    next if $in_words;
    report($-[0], $&) while $s =~ /"(\p{Ll}+)" : "\g1s"/g;
}
exit($failed ? 1 : 0);

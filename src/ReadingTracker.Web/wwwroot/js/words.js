// The words the scripts write themselves, all in one place, as Words/ has the site's in C#: the
// year's days in Your stats, which js/story.js draws by the hundred. Each says both languages, side
// by side, and which one is the page's (<html lang>).

const ukrainian = () => document.documentElement.lang === 'uk';
const say = (english, inUkrainian) => ukrainian() ? inUkrainian : english;

const weekdays = () => say(
    ['Sunday', 'Monday', 'Tuesday', 'Wednesday', 'Thursday', 'Friday', 'Saturday'],
    ['Неділя', 'Понеділок', 'Вівторок', 'Середа', 'Четвер', 'П’ятниця', 'Субота']);

/** As they go after a day's number. */
const months = () => say(
    ['January', 'February', 'March', 'April', 'May', 'June', 'July', 'August', 'September', 'October', 'November', 'December'],
    ['січня', 'лютого', 'березня', 'квітня', 'травня', 'червня', 'липня', 'серпня', 'вересня', 'жовтня', 'листопада', 'грудня']);

const shortMonths = () => say(
    ['Jan', 'Feb', 'Mar', 'Apr', 'May', 'Jun', 'Jul', 'Aug', 'Sep', 'Oct', 'Nov', 'Dec'],
    ['січ.', 'лют.', 'бер.', 'квіт.', 'трав.', 'черв.', 'лип.', 'серп.', 'вер.', 'жовт.', 'лист.', 'груд.']);

/** As Noun.Page.For has it in C#. */
function pagesBeside(whole) {
    const [ten, hundred] = [whole % 10, whole % 100];
    return ten === 1 && hundred !== 11 ? 'сторінка' : ten > 1 && ten < 5 && (hundred < 12 || hundred > 14) ? 'сторінки' : 'сторінок';
}

/** As StoryWords.PagesOn has it in C#. */
function pagesOn(day) {
    if (!day.read) {
        return say('nothing read', 'нічого не прочитано');
    }
    if (!day.pages) {
        return say('pages unknown', 'сторінки невідомі');
    }
    const whole = Math.round(day.pages);
    const pages = whole === 0
        ? say('under a page', 'менше сторінки')
        : say(whole === 1 ? '1 page' : `${whole} pages`, `${whole} ${pagesBeside(whole)}`);
    return day.unknown ? say(`${pages} and some unknown`, `${pages} і ще невідомо скільки`) : pages;
}

/** A day of the year and what was read on it: "Tuesday 3 March: 42 pages". */
export const dayInWords = day => say(
    `${weekdays()[day.weekday]} ${day.date} ${months()[day.month]}: ${pagesOn(day)}`,
    `${weekdays()[day.weekday]}, ${day.date} ${months()[day.month]}: ${pagesOn(day)}`);

export const shortMonth = month => shortMonths()[month];

/** A whole number as Figures.Whole writes it. */
export const figure = number => String(number).replace(/\B(?=(\d{3})+$)/g, say(',', '\u00a0'));

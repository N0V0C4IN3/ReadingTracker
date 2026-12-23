# QA checklist

What ReadingTracker should do, where that is decided, and what checks it. The QA agents work from this list, gaps first. `docs/agents/qa.md` has the rules.

- **Expected** names its source. A row whose source does not settle it says **Undecided**, and is a question for the owner before it is a bug.
- **Priority:** 1 is wrong or lost reading data, or one reader's data shown to another. 2 is a wrong result or a broken feature. 3 is minor.
- **How:** `auto` has a test. `gap` could have one and does not. `look` is checked by eye with `/verify`. `phone` and `Kindle` need the real device.
- **Covered by** names a test as `Class.Test`, or a plugin spec by its file and words. One or two tests that would fail first are named, not all of them.

Fixing a bug adds or changes a row here in the same pull request.

## Bookmarks and sessions

| ID | Scenario | Expected (source) | Pri | How | Covered by |
| --- | --- | --- | --- | --- | --- |
| BS-01 | First report on an untouched book | All of it is one ReadingSession in percent (ADR-0015) | 1 | auto | `BookmarkTests.A_first_report_on_an_untouched_book_is_all_reading` |
| BS-02 | First report after logging by hand | Only what goes past Amount read is credited (ADR-0015) | 1 | auto | `BookmarkTests.A_first_report_past_what_i_logged_by_hand_credits_only_the_difference` |
| BS-03 | The same position reported again | Records nothing (ADR-0015) | 1 | gap | The device does not resend one (`reporting_spec`: "does not report the same position twice"), and the widget counts one once; nothing sends Library an equal percent and counts its sessions |
| BS-04 | Two reports race | The difference is credited once; the loser is told to report again (ADR-0015) | 1 | auto | `BookmarkTests.Two_reports_racing_for_one_book_credit_the_difference_once` |
| BS-05 | Reports less than half an hour apart | One session that grows, with its duration (ADR-0015, #163) | 1 | auto | `BookmarkTests.A_report_within_half_an_hour_of_the_last_extends_that_session` |
| BS-06 | Reports further apart | A new session (ADR-0015) | 1 | auto | `BookmarkTests.A_report_after_a_longer_gap_starts_a_new_session` |
| BS-07 | Reports exactly half an hour apart | One session: "within half an hour" (ADR-0015, `CONTEXT.md`) | 2 | gap | Tests use 20 and 31 minutes |
| BS-08 | A late report dated before the sitting began | A session of its own (ADR-0015) | 2 | auto | `BookmarkTests.A_late_report_from_before_the_sitting_began_is_its_own_reading` |
| BS-09 | A report within half an hour of a session typed by hand | The typed one is never extended (ADR-0015) | 1 | auto | `BookmarkTests.A_device_never_extends_what_the_reader_logged_by_hand` |
| BS-10 | Percent: 10, 30, back to 20, on to 40 | Amount read is 40% (ADR-0015, #280) | 1 | auto | `BookmarkTests.In_percentage_paging_back_and_reading_on_counts_nothing_twice` |
| BS-11 | Pages: back, then forward | Measured from the last Bookmark (ADR-0015) | 1 | auto | `BookmarkTests.In_pages_paging_back_and_reading_on_is_measured_from_the_bookmark_as_before` |
| BS-12 | Percent: a report behind Amount read | Records nothing; the Bookmark moves (ADR-0015) | 1 | auto | `BookmarkTests.In_percentage_a_report_behind_amount_read_records_nothing_and_moves_the_bookmark` |
| BS-13 | Percent: a re-read on the device | Records nothing until it passes Amount read (ADR-0015) | 2 | auto | `BookmarkTests.In_percentage_a_re_read_on_the_device_records_nothing` |
| BS-14 | Pages: a Finished book re-read on the device | Sessions as it goes; still `Finished` (ADR-0010, ADR-0015) | 2 | gap | `BookmarkTests.A_report_leaves_a_book_being_read_or_already_finished_as_it_is` covers the status; not a whole re-read from the start |
| BS-15 | A report on Want to Read, On Hold, Dropped | Becomes `Reading` (ADR-0015) | 2 | auto | `BookmarkTests.A_report_means_the_book_is_being_read` |
| BS-16 | Switching TrackingMethod between two reports | The next is measured by the method now set (ADR-0015) | 1 | gap | |
| BS-17 | Correcting or deleting a device's session | The Bookmark stays; it is still a device's session (ADR-0015) | 2 | auto | `BookmarkTests.Correcting_sessions_leaves_the_bookmark_where_the_device_put_it`, `BookmarkTests.Correcting_a_devices_session_keeps_it_a_devices_session` |
| BS-18 | A percent below 0, above 100, or missing | Refused (ADR-0015: a percentage) | 2 | auto | `BookmarkTests.Refuses_a_position_that_is_not_in_the_book`, `BookmarkTests.Refuses_a_report_that_does_not_say_where` |
| BS-19 | Catalog down when the baseline needs the length | 503, nothing recorded (ADR-0015) | 1 | auto | `BookmarkTests.Will_not_take_a_first_report_while_the_books_length_cannot_be_looked_up`, `BookmarkTests.In_percentage_will_not_take_a_report_measured_against_pages_while_the_length_cannot_be_looked_up` |
| BS-20 | Many small reports over a whole book | The sessions add up to where the device is, with no drift (ADR-0015) | 1 | gap | |

## Amount read, page counts and units

| ID | Scenario | Expected (source) | Pri | How | Covered by |
| --- | --- | --- | --- | --- | --- |
| AR-01 | Several sessions, logged in any order | Their sum (ADR-0010) | 1 | auto | `ReadingSessionTests.Adds_my_reading_up_the_same_whatever_order_i_logged_it_in` |
| AR-02 | Logging past the end | Kept as stated; the total stops at the whole book (ADR-0010) | 1 | auto | `ReadingSessionTests.Stops_my_total_at_the_whole_book_however_much_i_log` |
| AR-03 | Fixing the page count afterwards | The full amount is still there to count (ADR-0010) | 1 | auto | `ReadingSessionTests.Keeps_what_i_logged_so_a_page_count_i_fix_later_still_adds_up` |
| AR-04 | A session of nothing | Refused (ADR-0010) | 2 | auto | `ReadingSessionTests.Refuses_a_session_in_which_nothing_was_read` |
| AR-05 | One page to go, or one page read of a long book | Never 100%, never 0% (`CONTEXT.md`, Amount read) | 2 | auto | `ProgressTests.A_page_still_to_go_is_never_a_hundred_percent`, `ProgressTests.A_little_of_a_long_book_is_never_nought_percent` |
| AR-06 | The reader's own page count | Used for every figure; the shared Book is unchanged (`CONTEXT.md`, Effective page count) | 1 | auto | `PageCountOverrideTests.Uses_my_count_when_converting_between_pages_and_percentage`, `PageCountOverrideTests.Never_writes_my_correction_back_to_the_shared_catalog` |
| AR-07 | Clearing it | Back to the Catalog's count (#27) | 2 | auto | `PageCountOverrideTests.Goes_back_to_the_catalogs_count_when_i_clear_my_correction` |
| AR-08 | Changing to another edition | History stays; the old edition's own count goes (#146) | 2 | auto | `ChangeBookTests.Points_my_entry_at_the_edition_i_am_actually_reading_and_keeps_what_i_have_done`, `ChangeBookTests.Drops_the_page_count_i_set_for_the_edition_i_no_longer_have` |
| AR-09 | Unknown length, one unit logged | The total in that unit, no percent made up (`CONTEXT.md`, Amount read) | 2 | auto | `ProgressTests.Without_a_length_the_total_is_said_in_the_unit_it_was_logged_and_no_percent_is_made_up` |
| AR-10 | Unknown length, both units logged | Said not to be known (ADR-0010) | 2 | auto | `ProgressTests.Both_units_with_no_length_to_bridge_them_say_nothing_rather_than_a_smaller_number` |
| AR-11 | A Catalog page count of zero | No length (`CONTEXT.md`, Effective page count: may be unknown) | 2 | auto | `PageCountOverrideTests.Treats_a_page_count_of_zero_from_the_catalog_as_no_page_count` |
| AR-12 | Switching TrackingMethod | Past sessions keep their unit; only the display converts (`CONTEXT.md`, TrackingMethod) | 1 | auto | `PercentageTrackingTests.Keeps_the_pages_i_logged_exactly_as_i_logged_them_when_i_switch` |
| AR-13 | Switching there and back several times | Every figure returns to what it was (`CONTEXT.md`, TrackingMethod) | 1 | gap | |
| AR-14 | Correcting a session after a switch | It takes the method now set (ADR-0010) | 2 | auto | `CorrectReadingSessionTests.Records_my_correction_in_the_units_i_am_now_tracking_in` |
| AR-15 | A converted percentage | One decimal place at most (#39) | 3 | auto | `PercentageTrackingTests.Does_not_hand_me_a_percentage_with_fifteen_decimal_places` |

## Days, zones and clocks

| ID | Scenario | Expected (source) | Pri | How | Covered by |
| --- | --- | --- | --- | --- | --- |
| DY-01 | A session just after the reader's midnight | The new day, in the reader's zone (`CONTEXT.md`, Streak) | 1 | auto | `SessionDaysTests.A_report_just_after_midnight_lands_on_the_new_day_in_the_readers_zone`, `DailyPagesTests.A_session_just_after_midnight_belongs_to_the_new_day_in_the_readers_zone` |
| DY-02 | A session across midnight, on the web | The day it began (ADR-0018) | 2 | gap | |
| DY-03 | A session across midnight, on the widget | Shared between its two days, losing nothing (ADR-0018) | 2 | auto | `WidgetTests.Splits_a_session_across_midnight_by_the_time_in_each_day_losing_nothing` |
| DY-04 | Clocks go forward, widget | The minutes that passed (ADR-0018) | 2 | auto | `WidgetTests.Counts_the_minutes_that_passed_when_the_clocks_go_forward` |
| DY-05 | Clocks go back, widget | The repeated hour counts once each time it passes; 30 days still (ADR-0018) | 2 | gap | |
| DY-06 | A web streak, chart and calendar over both clock changes | No day lost or doubled (`CONTEXT.md`, Streak) | 2 | gap | Web tests use fixed offsets |
| DY-07 | Finishing just after midnight on 1 January, east of UTC | Finished on 1 January, and in that year's goal (#217) | 1 | auto | `GatewayLibraryClientFinishedDayTests.Finishing_a_book_says_the_readers_own_day_not_the_utc_one` |
| DY-08 | Finished with no day and no zone (the plugin) | Today's UTC date (`CONTEXT.md`, Finished on) | 2 | auto | `FinishedOnTests.Marking_a_book_finished_stamps_today` |
| DY-09 | Finished on an unknown day | No day, and in no year's goal (`CONTEXT.md`, Finished on) | 2 | auto | `FinishedOnTests.A_book_finished_on_a_day_nobody_knows_has_no_day_and_counts_toward_no_year` |
| DY-10 | A device clock in the future | **Undecided:** the session is dated when the reading happened (ADR-0015), but nothing says what a date still to come means for sittings and days | 2 | gap | The widget is not fooled: `WidgetTests.Is_not_fooled_about_the_current_book_by_a_date_still_to_come` |
| DY-11 | A device clock years in the past, then put right | **Undecided**, as DY-10 | 2 | gap | |

## Streak, goals, pace and totals

| ID | Scenario | Expected (source) | Pri | How | Covered by |
| --- | --- | --- | --- | --- | --- |
| ST-01 | Not read yet today | The Streak counts from yesterday (`CONTEXT.md`, Streak) | 2 | auto | `ReadingYearTests.Counts_the_run_going_now_from_yesterday_until_today_is_read` |
| ST-02 | A day missed | It ends (`CONTEXT.md`, Streak) | 2 | auto | `ReadingYearTests.A_day_missed_ends_the_run` |
| ST-03 | A Streak over New Year | The web looks within one year, the widget over all time (ADR-0018) | 3 | gap | |
| ST-04 | The goal's count | Books whose Finished on falls in the year, counted each time (`CONTEXT.md`, ReadingGoal) | 2 | auto | `ReadingGoalTests.Sets_a_goal_and_counts_only_the_books_finished_that_year` |
| ST-05 | A book un-finished, or removed | The count follows, and the header's badge with it (`CONTEXT.md`, ReadingGoal) | 2 | gap | The announcement is tested (`GatewayLibraryClientAnnounceTests.A_removed_entry_is_announced_once`), the count after it is not |
| ST-06 | Goal pace, leap year included | By the days of that year (#141) | 3 | auto | `GoalPaceTests.Counts_a_leap_year_by_its_own_length` |
| ST-07 | Quick changes to the goal, or a failed save | The last one is saved; a failure puts the goal back (#311) | 2 | auto | `GoalKeeperTests.Several_quick_choices_show_at_once_and_are_one_save_of_the_last`, `GoalKeeperTests.A_save_that_fails_says_so_and_puts_the_goal_back` |
| ST-08 | Pages a day, and the forecast | Over calendar days since the first session (#274) | 2 | auto | `ReadingPaceTests.The_rate_still_divides_by_the_calendar_days_not_the_days_read` |
| ST-09 | Days read | Distinct days with a session, in the reader's zone (#274) | 2 | auto | `ReadingPaceTests.Days_read_are_the_readers_days_not_utc` |
| ST-10 | One reader's year worked out by hand: both units, two books, a corrected session, an unknown length | The shelf, Book page, Your stats and widget all agree with it, but for the differences ADR-0018 names | 1 | gap | Each is tested alone, on its own data |

## Tokens and who sees what

| ID | Scenario | Expected (source) | Pri | How | Covered by |
| --- | --- | --- | --- | --- | --- |
| TK-01 | A DeviceToken | Acts as its Reader; its secret is shown once (ADR-0014) | 1 | auto | `DeviceTokenTests.Acts_as_the_reader_who_minted_it`, `DeviceTokenTests.Hands_the_secret_over_once_at_minting` |
| TK-02 | A revoked DeviceToken | Refused from then on, covers included (ADR-0014) | 1 | auto | `DeviceTokenTests.A_revoked_device_is_refused_from_then_on`, `CoverTests.Turns_away_a_device_once_it_is_revoked` |
| TK-03 | A device managing DeviceTokens or the widget's address | Refused (ADR-0014, ADR-0018) | 1 | auto | `DeviceTokenTests.Does_not_let_a_device_mint_device_tokens`, `WidgetTests.Is_managed_only_by_a_reader_in_person` |
| TK-04 | A WidgetToken replaced or revoked, or nonsense | 404 with no body (ADR-0018) | 1 | auto | `WidgetTests.Says_nothing_to_a_token_that_does_not_open_anything` |
| TK-05 | A WidgetToken as a bearer token | Refused (ADR-0018) | 1 | auto | `WidgetTests.Is_not_a_way_to_sign_in` |
| TK-06 | A made-up `X-Reader-Id` | Thrown away (ADR-0007) | 1 | auto | `ReaderIdentityTests.Throws_away_a_reader_header_the_caller_made_up` |
| TK-07 | Another reader's shelf, sessions, Quotes, devices | Not found, never shown or changed (`CONTEXT.md`, Reader) | 1 | auto | `LibraryEntryTests.Shows_me_only_my_own_library`, `CorrectReadingSessionTests.Refuses_to_touch_someone_elses_reading`, `QuoteTests.Another_reader_can_neither_see_my_quotes_nor_add_to_them`, `DeviceTokenTests.Never_lists_another_readers_devices` |
| TK-08 | Every Library route with another reader's ids, listed from the routes themselves | None answers with data (`CONTEXT.md`, Reader) | 1 | gap | Tested route by route, so a new route could be missed |
| TK-09 | Signing out, then in as someone else, in one browser | Nothing of the first reader's is left (ADR-0009) | 1 | auto | `ShelfMemoryTests.Another_reader_never_gets_the_kept_shelf`, `DevSignInAuthorizationHandlerTests.Sends_the_reader_who_is_signed_in_now_not_the_one_who_was` |
| TK-10 | Dev sign-in outside Development | Off, whatever the configuration says (ADR-0008) | 1 | auto | `DevSignInStaysOffOutsideDevelopmentTests.Configuration_alone_does_not_enable_it_outside_development` |

## Limits, public pages and shared links

| ID | Scenario | Expected (source) | Pri | How | Covered by |
| --- | --- | --- | --- | --- | --- |
| PB-01 | More searches, or books by hand, than a minute allows | 429 with `Retry-After` (ADR-0013) | 2 | auto | `RateLimitTests.Turns_a_reader_away_once_they_have_searched_enough_for_one_minute`, `RateLimitTests.Bounds_adding_by_hand_separately_and_more_tightly` |
| PB-02 | A visitor's pace | By their own address, believed only from the Pi's proxy (ADR-0013) | 2 | auto | `RateLimitTests.Counts_visitors_behind_the_trusted_proxy_by_the_address_it_forwards`, `RateLimitTests.Ignores_a_forwarded_address_from_anywhere_but_the_trusted_proxy` |
| PB-03 | A widget asked too often | Turned away the same whether its token is real or not (ADR-0018) | 2 | auto | `WidgetTests.Turns_each_token_away_past_its_own_pace_whether_or_not_it_is_real` |
| PB-04 | A public Book page, signed out | The Book alone; everything else still needs a sign-in (ADR-0019) | 1 | auto | `PublicBookTests.Lets_anybody_read_one_books_details_as_nobody`, `PublicBookTests.Turns_a_caller_with_no_reader_away_from_everything_else` |
| PB-05 | A public read with a wrong token | 401, not treated as signed out (ADR-0019) | 1 | auto | `PublicBookTests.Refuses_a_wrong_token_rather_than_take_it_for_none` |
| PB-06 | A Recommendation | The Book and the chosen name, nothing else of the Reader (ADR-0020) | 1 | auto | `RecommendationTests.A_link_says_the_book_and_my_name_to_anybody_and_nothing_else_of_me` |
| PB-07 | Its book leaves the shelf | The name goes, from the preview's picture too (ADR-0020, ADR-0021) | 1 | auto | `RecommendationTests.Goes_when_the_book_leaves_my_shelf`, `PreviewTests.Stops_putting_a_stopped_links_name_on_its_picture_at_once` |
| PB-08 | A code for one Book on another's address | Ignored; the Book still shows (ADR-0020) | 2 | auto | `PreviewTests.Believes_a_code_only_for_the_book_it_was_shared_for` |
| PB-09 | A reader's 501st Recommendation | At most 500 at a time (ADR-0020) | 3 | gap | |
| PB-10 | Markup in a title, a name or an author | Shown as text (ADR-0021) | 1 | auto | `PreviewTests.Writes_a_title_into_the_page_as_text_and_never_as_markup` |
| PB-11 | A cover from any other host | Never fetched (ADR-0019) | 1 | auto | `CoverTests.Fetches_from_a_cover_host_only` |
| PB-12 | A preview while Catalog or Library is down | Not to be kept (ADR-0021) | 3 | auto | `PreviewTests.Says_a_preview_made_while_catalog_was_out_of_reach_is_not_to_be_kept` |

## Quotes, import and export

| ID | Scenario | Expected (source) | Pri | How | Covered by |
| --- | --- | --- | --- | --- | --- |
| QX-01 | The same highlight sent again, or many times at once | One Quote, its note updated (ADR-0017) | 1 | auto | `QuoteTests.A_retried_save_is_one_quote_not_two`, `QuoteTests.Many_saves_of_one_highlight_at_once_are_one_quote_and_no_failure` |
| QX-02 | The same words highlighted twice | Two Quotes (ADR-0017) | 2 | auto | `QuoteTests.The_same_words_highlighted_again_are_a_second_quote` |
| QX-03 | Editing one in the web app | The note only; the passage never changes (ADR-0017) | 2 | auto | `QuoteTests.The_passage_is_the_books_words_and_nothing_changes_it` |
| QX-04 | Taking the book off the shelf | Its sessions and Quotes go; the shared Book stays (#28, `CONTEXT.md`, Quote) | 1 | auto | `RemoveFromLibraryTests.Leaves_the_sessions_nowhere_to_be_found`, `QuoteTests.Taking_the_book_off_my_shelf_takes_its_quotes_with_it` |
| QX-05 | Importing from Hardcover, Goodreads and StoryGraph | Statuses, days and ISBNs as each site writes them (#139, #196) | 2 | auto | `LibraryExportTests.Reads_a_goodreads_row_unwraps_its_isbn_formulas_and_leaves_the_translator_out`, `LibraryExportTests.Reads_a_storygraph_row` |
| QX-06 | Importing a book already on the shelf | Left as it is (#139) | 1 | auto | `LibraryImporterTests.A_book_already_on_the_shelf_is_left_exactly_as_it_is` |
| QX-07 | An import faster than the Gateway allows | Waits and goes on (ADR-0013) | 2 | auto | `LibraryImporterTests.Waits_out_the_gateways_pace_and_tries_again` |
| QX-08 | An import stopped halfway and run again | Finishes with nothing doubled (#139: a book on the shelf is left alone) | 2 | gap | |
| QX-09 | Export, then import | Every status and day as it was, unknown days still unknown (#215, #217) | 1 | auto | `GoodreadsCsvTests.A_shelf_of_every_status_comes_back_through_the_import`, `GoodreadsCsvTests.A_book_finished_on_an_unknown_day_comes_back_with_no_day` |
| QX-10 | Exporting a shelf whose details did not load | No file, rather than part of one (#215) | 1 | auto | `ShelfFileTests.A_shelf_with_any_book_missing_its_details_is_not_loaded` |
| QX-11 | Cyrillic titles out and back in | Unchanged (#215) | 2 | gap | |
| QX-12 | The exported file in StoryGraph, Hardcover and Goodreads | Taken in unedited (#214) | 3 | look | Never done: #214 was closed without it. By hand, with a made-up shelf |

## Catalog

| ID | Scenario | Expected (source) | Pri | How | Covered by |
| --- | --- | --- | --- | --- | --- |
| CT-01 | Google Books down or without a match | Open Library is asked (#5) | 2 | auto | `ProviderFallbackTests.Falls_back_to_the_second_provider_when_the_first_cannot_be_reached` |
| CT-02 | Both down | "Unavailable", never "no results" (#5) | 2 | auto | `ProviderFallbackTests.Reports_unavailable_rather_than_no_results_when_every_provider_is_down` |
| CT-03 | One ISBN twice | One Book (#4) | 2 | auto | `CachedBookTests.Stores_one_book_when_the_provider_returns_the_same_isbn_twice` |
| CT-04 | Two readers search one new ISBN at once | One Book (#4) | 2 | gap | |
| CT-05 | A book by hand, past what is allowed | Refused, naming the field (#104) | 2 | auto | `ManualBookEntryTests.Refuses_details_it_cannot_honour_and_names_the_field` |
| CT-06 | The Google Books key | In a header; never in an address or a log (#103) | 1 | auto | `ApiKeyHandlingTests.Sends_the_key_to_google_as_a_header_and_never_in_the_uri`, `ApiKeyHandlingTests.Never_writes_the_key_to_its_logs` |
| CT-07 | Details looked up ahead | The list does not wait; a failure rests, then tries at a later listing (ADR-0022) | 3 | auto | `BookDetailsTests.Looks_up_a_listed_book_before_it_is_opened_and_the_list_does_not_wait_for_it` |
| CT-08 | Catalog down while the shelf is listed | Entries without their details (#22) | 2 | auto | `LibraryBookDetailsTests.Still_gives_me_my_shelf_when_the_catalog_is_down` |

## Plugin

Under every row: reading is never blocked, and nothing is raised into KOReader (`readingtracker.koplugin/README.md`, #119).

| ID | Scenario | Expected (source) | Pri | How | Covered by |
| --- | --- | --- | --- | --- | --- |
| PL-01 | Reading offline | The report is kept, then sent with the time it was read (README) | 1 | auto | `reporting_spec`: "keeps a report that could not be sent and sends it at the next chance, with its own time" |
| PL-02 | Any time it is offline | Wifi is never turned on (README) | 2 | auto | `reporting_spec`: "never asks the network manager to turn wifi on" |
| PL-03 | The server answers 5xx to a report | Kept, sent later (#127: any failure but a 401) | 1 | auto | `reporting_spec`: "waits a whole interval before trying again after a report that failed" |
| PL-04 | The server answers 409 to a report | Reported again, credited once (ADR-0015) | 1 | gap | |
| PL-05 | A success whose body is not JSON (a captive portal) | Not taken as sent (#127: any failure is kept) | 2 | gap | Tested for Quotes only |
| PL-06 | Sleep in the middle of a request | Nothing lost, nothing counted twice (README) | 1 | gap | The specs' network answers at once. Then on a Kindle |
| PL-07 | A server that never answers | Reading goes on (README) | 1 | Kindle | |
| PL-08 | A refused token | Said once, naming the config file; nothing more is sent (#125) | 2 | auto | `reporting_spec`: "says the token was refused once and sends nothing more this session" |
| PL-09 | A missing or broken config file | KOReader opens as usual, and the plugin says what is wrong (README) | 2 | gap | Then on a Kindle |
| PL-10 | A Quote saved offline | Kept, sent once, in order (ADR-0017) | 1 | auto | `quoting_spec`: "sends the kept ones first, in order, when the next is saved online" |
| PL-11 | Backing out of linking while saving a Quote | Nothing sent or kept (ADR-0017) | 2 | auto | `quoting_spec`: "sends and keeps nothing on not now, and says so" |
| PL-12 | An update that fails at any step | The plugin is as it was (README) | 1 | auto | `installing_spec`: "puts the old plugin back when the new one cannot be put in place" |
| PL-13 | An update not from this repository's release | Refused (README) | 1 | auto | `installing_spec`: "refuses a file that is not this repository's release" |
| PL-14 | An update | The reader's config is kept (README) | 1 | auto | `installing_spec`: "follows the redirect, swaps the plugin in, and keeps the reader's config" |
| PL-15 | Betas | Offered only when asked for (#296) | 2 | auto | `updating_spec`: "are not offered unless the reader asked for them" |
| PL-16 | The last page | Asked once whether it is finished; never for a Finished book (#128) | 2 | auto | `finishing_spec`: "asks at the end of a book the reader has not finished, and marks it finished on yes" |
| PL-17 | A search's results | Read from the shape Catalog really sends (#133) | 2 | auto | `search_spec`: "searches with the title and author filled in, and links what is picked" |
| PL-18 | Its menus, power button, wifi and a real update, on the device | As the README says | 2 | Kindle | |

## Web

Look at each at phone and desktop width, dark and light.

| ID | Scenario | Expected (source) | Pri | How | Covered by |
| --- | --- | --- | --- | --- | --- |
| WB-01 | A new reader's shelf, stats, Devices, and an empty tab | Each says it is empty and what to do; no stray figures (#51) | 2 | look | |
| WB-02 | A book with nothing logged | A dash and "nothing logged yet" (#274) | 3 | look | `ReadingPaceTests.A_book_with_no_sessions_has_no_days_read_in_any_status` |
| WB-03 | Very long titles and many authors | Nothing is wider than the page or cut mid-word (#169) | 3 | look | |
| WB-04 | Cyrillic titles and names, on the pages and the preview card | Drawn in full (ADR-0021) | 2 | look | `PreviewTests.Draws_a_card_for_a_title_and_a_name_in_scripts_its_type_does_not_have` covers scripts the card lacks |
| WB-05 | No cover, or one that never loads | The book's initial, in the jacket's place (#269) | 3 | look | |
| WB-06 | Every page at 390 px | No sideways scroll (#169) | 2 | look | |
| WB-07 | A phone text field with the keyboard up | The keyboard check passes (`docs/agents/mobile-keyboard-check.md`) | 2 | look | Then on a phone |
| WB-08 | Turning the phone upright | The book that was in front is in view (#277) | 3 | look | |
| WB-09 | The session ends while the app is open | Said so, with a way to sign in (#45) | 2 | look | `GatewayLibraryClientChangeTests.Reports_when_the_session_has_ended` |
| WB-10 | The Gateway is down | Said so; nothing on the page is lost (#45) | 2 | look | `GatewayLibraryClientChangeTests.Reports_when_the_gateway_cannot_be_reached_at_all` |
| WB-11 | Signing in with Google | The reader's own shelf (#40) | 1 | look | Not possible locally (ADR-0009): the owner checks it |
| WB-12 | An overlay: Escape, a tap outside, focus, the page behind | As `docs/agents/ui-overlays.md` says | 3 | look | |

## Upgrades

| ID | Scenario | Expected (source) | Pri | How | Covered by |
| --- | --- | --- | --- | --- | --- |
| UP-01 | An empty database | Every migration applies | 2 | auto | Every service test starts from one |
| UP-02 | A database with data from before each migration | It applies, and the data reads the same afterwards (ADR-0006; ADR-0010 for `RecordSessionsAsAmountRead`) | 1 | gap | |
| UP-03 | Two copies of a service starting at once | One migrates, the other waits (ADR-0006) | 2 | gap | |
| UP-04 | A released plugin (0.3.3 and before) with today's server | Every request it sends still works (ADR-0014: a device syncs on its own) | 1 | gap | |
| UP-05 | Today's plugin with the server on `master` | Nothing breaks reading (README) | 2 | gap | |
| UP-06 | An old copy of the web app left open over a deploy | **Undecided** | 3 | gap | |

## Fixed bugs

Every bug fixed so far, with what would catch it coming back. Issue numbers and pull request numbers share one sequence. Purely visual changes of taste are left out.

| Fixed in | What was wrong | How | Covered by |
| --- | --- | --- | --- |
| #12 | Two services starting together raced on migrations | gap | UP-03 |
| #39 | A converted percentage had fifteen decimals | auto | AR-15 |
| #40 | A shelf never loaded through Google sign-in | look | WB-11 |
| #65 | Dark mode's status options could not be read | look | The app's own list since #177: open the status menu, dark |
| #86 | Silent sign-in was never allowed to load, and cost ten seconds | look | WB-11, on the deployed app |
| #88 | The header broke into two rows on a phone | look | WB-06 |
| #89 | Services died when Postgres was still starting | gap | Start a service against a Postgres that answers 57P03 at first |
| #94 | A header showed over the sign-in screen | look | WB-11 |
| #95, #97, #189 | The coloured background stopped short on phones | phone | Fast scroll on a long shelf, in Safari and Chrome |
| #100 | A date field left its card on a phone | look | WB-06, with Log reading open |
| #101 | The search dock's grip changed shape when dragged | look | Drag it, and tap it |
| #102 | The search dock jumped as it opened | look | First and second open |
| #108 | A new page of results opened part-way down | look | Next, on a phone and a desktop |
| #109, #118 | The keyboard hid the search box, or threw it up the screen | phone | WB-07 |
| #133 | Every plugin search came back empty | auto | PL-17 |
| #142 | Broken marks round the welcome quote | look | Signed out |
| #144 | The site was unreachable while every container was healthy | look | On the Pi, the owner's |
| #167 | The account menu let the shelf show through | look | WB-12 |
| #169 | The Book page could be pushed sideways | look | WB-06 |
| #179 | Swiping the search dock scrolled the shelf behind | phone | |
| #181 | The page stepped sideways when a scrollbar arrived | look | Open a long book's description, desktop |
| #190 | Swiping to All flashed the old cards | phone | |
| #193 | Phones kept the old icon | phone | |
| #194 | A grey stub at the start of the slider | look | Log reading on a book not begun |
| #197, #217 | An import's undated books counted as finished today | auto | DY-09, `LibraryImporterTests.A_book_read_on_a_day_the_export_never_said_is_finished_on_an_unknown_day` |
| #208 | Tapping search on a phone turned the shelf sideways | look | WB-07 |
| #209, #217 | Finished on was the UTC day | auto | DY-07 |
| #216, #315 | A big shelf came back without titles or covers | auto | `LibraryBookDetailsTests.A_shelf_larger_than_one_catalog_lookup_still_gets_every_books_details`, `BatchBookLookupTests.A_full_lookup_fits_in_the_address_a_server_reads` |
| #222 | A long history was squeezed, not scrolled | look | Show more, with a year of reading seeded |
| #224 | The site answered 404 when its host stopped | look | The deployed app, the owner's |
| #238 | Descriptions lost their paragraphs | auto | `BookDetailsTests.Asks_google_books_once_for_a_book_a_search_found_and_keeps_its_paragraphs` |
| #269, #272 | Cards jumped as their covers loaded | look | WB-05, on a slow connection |
| #274 | "Days reading" counted days nobody read | auto | ST-09 |
| #280 | Paging back and reading on counted twice | auto | BS-10 |
| #285 | The desktop shelf froze | look | Fifty books (`tools/dev/seed-shelf.sql`), scrolling and changing tabs |
| #315 | Connections to Postgres were refused under load | look | `tools/perf/run.sh` (`docs/agents/performance.md`) |

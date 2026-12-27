local _ = require("gettext")
return {
  name = "readingtracker",
  fullname = _("ReadingTracker"),
  description = _([[Links the book you are reading to your ReadingTracker shelf and reports where you are as you read.]]),
  -- The version: on develop, the next release's with -beta ("0.4.0-beta"); in a release, the
  -- release's ("0.4.0"). The release workflow refuses a plugin-v tag that does not match it,
  -- and stamps a test build's tag ("0.4.0-beta.294") into the zip's copy. The plugin's updater
  -- compares it with the releases on GitHub (README.md, Versions).
  version = "0.4.0-beta",
}

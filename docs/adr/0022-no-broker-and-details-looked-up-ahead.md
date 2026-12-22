# No broker, and a shelf's book details are looked up ahead

ADR-0003 added RabbitMQ to show event-driven communication, with two events: `BookCached` from
Catalog and `ReadingStatusChanged` from Library. Both were published and neither was ever consumed.
On the Pi the broker had two exchanges and no queues, so every message was dropped on arrival. It
still cost a container there and on every developer's machine, a secret, a container in two test
suites, and a wait at start-up.

The one job found for it was looking up a Book's longer details (description, publisher, categories)
before a reader opens it. A Book never looked up makes its page wait 1.2 to 1.6 s for a provider,
and looking it up while it was added to a shelf made adding wait instead.

## Decision

**RabbitMQ is removed, and Catalog looks details up by itself, in the background.**

- Library lists a shelf's Books from Catalog every time the shelf is shown. Catalog queues the ones
  in that list whose details were never looked up. No message and no new endpoint: the list already
  says which Books are on shelves.
- One worker (`DetailsAhead`) takes them one at a time, a second apart, and rests a minute when a
  lookup fails.
- Library confirms a Book, when it is added, given another edition or reported on by a device, with
  the same list lookup. That is answered from what Catalog has stored, so none of them wait for a
  provider any more.

## Considered Options

**Library publishing "book added" for Catalog to consume** would have given the broker its job. It is
the better shape once there are several consumers, or events that must not be lost. Here there is one
of each, on one machine, and a lost lookup is made up for at the next listing.

**Looking details up when a search caches a Book** was rejected: a search stores every result, and
most are never put on a shelf, so it would spend the provider's daily quota on Books nobody chose.

## Consequences

- The queue is in memory. A restart loses it, and the next listing of the shelf fills it again.
- The rest is for the whole queue, not for the provider that failed: while Google Books refuses
  requests, Open Library's Books wait too, and a Book whose lookup always fails costs a minute after
  each listing. Nobody waits on the queue, and it holds tens of Books, so a rest per provider is not
  worth its code yet.
- A Book opened within moments of being added may still wait for its provider, as before.
- Anything that needs events between services later starts from here: an outbox and a consumer first,
  then the broker.

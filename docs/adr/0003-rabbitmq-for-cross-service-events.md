# RabbitMQ for cross-service events, alongside synchronous REST

*Superseded by [ADR-0022](0022-no-broker-and-details-looked-up-ahead.md): nothing ever consumed either event, and the
broker is gone.*

Most inter-service calls are synchronous REST through the Gateway. RabbitMQ is added specifically to carry domain events between services, scoped to two concrete events rather than an open-ended eventing style: `ReadingStatusChanged` (published by Library when a LibraryEntry's status changes) and `BookCached` (published by Catalog when it persists a new Book). This was a deliberate choice to demonstrate event-driven communication without forcing every interaction into an artificial async shape.

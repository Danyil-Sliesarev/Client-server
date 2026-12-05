# ER-модель

```mermaid
erDiagram
    ACCOUNT ||--o{ RESOURCE : owns
    ACCOUNT ||--o{ RESERVATION : books
    RESOURCE ||--o{ RESERVATION : reserves
    ACCOUNT ||--o{ REVIEW : writes
    RESOURCE ||--o{ REVIEW : receives
    ACCOUNT ||--o{ LOGIN_SESSION : opens
    ACCOUNT ||--o{ BOOKING_NOTICE : receives
    RESERVATION ||--o{ BOOKING_NOTICE : emits
    ACCOUNT {
        int Id PK
        string Email UK
        string Role
        string PasswordHash
        string ExternalSubject UK
    }
    RESOURCE {
        int Id PK
        int OwnerId FK
        string Name
        string Type
        int HourlyPriceCents
        string PhotoKey
    }
    RESERVATION {
        int Id PK
        int ResourceId FK
        int ClientId FK
        datetime StartsAt
        datetime EndsAt
        string Status
    }
    REVIEW {
        int Id PK
        int ResourceId FK
        int AuthorId FK
        int Rating
    }
    LOGIN_SESSION {
        guid Id PK
        int AccountId FK
        string RefreshHash UK
        datetime ExpiresAt
        datetime RevokedAt
    }
    BOOKING_NOTICE {
        int Id PK
        int ReservationId FK
        int RecipientId FK
        string Event
        datetime PublishedAt
    }
```

Для відгуків пара (ResourceId, AuthorId) унікальна. Для бронювань обмеження
перетинів діє на ненульові активні інтервали [StartsAt, EndsAt) одного ресурсу.

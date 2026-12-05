# ER-модель

```mermaid
erDiagram
    ACCOUNT ||--o{ RESOURCE : owns
    ACCOUNT ||--o{ RESERVATION : books
    RESOURCE ||--o{ RESERVATION : reserves
    ACCOUNT ||--o{ REVIEW : writes
    RESOURCE ||--o{ REVIEW : receives
    ACCOUNT {
        int Id PK
        string Email UK
        string Role
    }
    RESOURCE {
        int Id PK
        int OwnerId FK
        string Name
        string Type
        int HourlyPriceCents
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
```

# Flow :: Login
- project: workshop

## User Flow
1. Client call Login API with input (username and password)
   - 1.1 Validate input (username and password)
2. API return response (success or failure)
   - 2.1 Check username and password in database
   - 2.2 Password encode with bcrypt
   - 2.3 Generate JWT token(stateless) if authentication is successful
   - 2.4 Insert login activity log into database
   - 2.5 Return response with JWT token if authentication is successful
3. If success, client stores JWT token 
4. If failure, client shows error message

## Input validation in table format

| Field    | Validation Rule          | Error code |Error message | 
|----------|-------------------------|---------------|----------------|
| username | Required, min length 3  | 400 | Invalid username |
| password | Required, min length 6  | 400 | Invalid password |

## Business Rules
- Username must be unique.
- Password must be stored securely using bcrypt hashing.
- JWT token must be generated for successful authentication.
- Login activity must be logged with status (success or failure) and IP address.
- API must return appropriate error codes for input validation, unauthorized access, and internal server errors.

## API spec

### Login API
- POST /api/v1/auth/login/
```
{
    "username": "string",
    "password": "string"
}
```````

- Response 200
```
{
    "id": "string",
    "username": "string",
    "first_name": "string",
    "last_name": "string",
    "access_token": "string"
}
```

- Response 400
```
{
    "error": "error_message from input validation"
}
```
- Response 401
```
{
    "error": "Unauthorized"
}
```

- Response 500
```
{
    "error": "Internal server error"
}
```

## Database design
- database name = demo_workshop

### Users table
| Field       | Type    | Constraints                  |
|-------------|---------|-----------------------------|
| id          | UUID    | Primary key                  |
| username    | String  | Unique, Not null             |
| password    | String  | Not null                     |
| first_name  | String  |                             |
| last_name   | String  |                             |
| created_at  | DateTime| Not null                     |
| updated_at  | DateTime| Not null                     |

### Login activity table
| Field       | Type    | Constraints                  |
|-------------|---------|-----------------------------|
| id          | UUID    | Primary key                  |
| user_id     | UUID    | Foreign key to Users table   |
| login_time  | DateTime| Not null                     |
| status      | String  | Not null, values: success, failure |
| ip_address  | String  |                             |
| created_at  | DateTime| Not null                     |
| updated_at  | DateTime| Not null                     |
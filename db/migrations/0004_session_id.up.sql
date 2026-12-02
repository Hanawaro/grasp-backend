ALTER TABLE auth.refresh_tokens
    ADD COLUMN session_id uuid NULL;

-- Старые записи не знают о цепочках: каждая становится отдельной сессией
UPDATE auth.refresh_tokens
SET session_id = id
WHERE session_id IS NULL;

ALTER TABLE auth.refresh_tokens
    ALTER COLUMN session_id SET NOT NULL;

CREATE INDEX refresh_tokens_user_session_idx
    ON auth.refresh_tokens (user_id, session_id)
    WHERE revoked_at IS NULL;

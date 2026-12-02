DROP INDEX IF EXISTS auth.refresh_tokens_user_session_idx;

ALTER TABLE auth.refresh_tokens
    DROP COLUMN IF EXISTS session_id;

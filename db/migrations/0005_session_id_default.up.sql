-- Совместимость со старой сборкой API: если клиент не передаёт session_id,
-- строка всё равно вставится (каждый refresh станет отдельной сессией).
ALTER TABLE auth.refresh_tokens
    ALTER COLUMN session_id SET DEFAULT gen_random_uuid();

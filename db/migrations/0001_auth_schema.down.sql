-- Откат схемы auth. Схема и журнал auth.schema_migrations остаются на месте,
-- чтобы мигратор мог удалить запись о применённой миграции.
DROP TRIGGER IF EXISTS users_set_updated_at ON auth.users;
DROP FUNCTION IF EXISTS auth.set_updated_at();

DROP TABLE IF EXISTS auth.audit_logs;
DROP TABLE IF EXISTS auth.user_tokens;
DROP TABLE IF EXISTS auth.refresh_tokens;
DROP TABLE IF EXISTS auth.user_roles;
DROP TABLE IF EXISTS auth.role_permissions;
DROP TABLE IF EXISTS auth.permissions;
DROP TABLE IF EXISTS auth.roles;
DROP TABLE IF EXISTS auth.users;

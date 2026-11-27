INSERT INTO auth.permissions (code, description) VALUES
    ('users.read', 'Просмотр пользователей'),
    ('users.manage', 'Блокировка и разблокировка пользователей'),
    ('users.manage_roles', 'Назначение ролей пользователям'),
    ('sessions.revoke', 'Отзыв сессий пользователей'),
    ('roles.read', 'Просмотр ролей и прав'),
    ('audit.read', 'Просмотр журнала аудита')
ON CONFLICT (code) DO NOTHING;

INSERT INTO auth.roles (name, description) VALUES
    ('admin', 'Администратор: управление пользователями, ролями и аудитом'),
    ('user', 'Обычный пользователь')
ON CONFLICT (name) DO NOTHING;

INSERT INTO auth.role_permissions (role_id, permission_code)
SELECT r.id, p.code
FROM auth.roles r
CROSS JOIN auth.permissions p
WHERE r.name = 'admin'
ON CONFLICT (role_id, permission_code) DO NOTHING;

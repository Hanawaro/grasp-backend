-- Откат seed-миграции. Удаление ролей упадёт, если роли уже назначены
-- пользователям (auth.user_roles) — это защита от потери данных.
DELETE FROM auth.role_permissions
WHERE role_id IN (SELECT id FROM auth.roles WHERE name IN ('admin', 'user'));

DELETE FROM auth.roles
WHERE name IN ('admin', 'user');

DELETE FROM auth.permissions
WHERE code IN (
    'users.read',
    'users.manage',
    'users.manage_roles',
    'sessions.revoke',
    'roles.read',
    'audit.read'
);

using Npgsql;

namespace CareConnect.Chat.Api;

public static class DatabaseInitializer
{
    public static async Task InitializeAsync(NpgsqlDataSource dataSource, CancellationToken cancellationToken)
    {
        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        await using var command = new NpgsqlCommand(
            """
            CREATE TABLE IF NOT EXISTS conversations (
                id text PRIMARY KEY,
                customer_name text NOT NULL,
                subject text NOT NULL,
                status text NOT NULL CHECK (status IN ('Active', 'Waiting', 'Closed')),
                assigned_agent text NULL,
                created_at timestamptz NOT NULL
            );

            CREATE TABLE IF NOT EXISTS messages (
                id uuid PRIMARY KEY,
                conversation_id text NOT NULL REFERENCES conversations(id),
                sender text NOT NULL,
                text text NOT NULL,
                created_at timestamptz NOT NULL
            );
            CREATE INDEX IF NOT EXISTS ix_messages_conversation_created
                ON messages (conversation_id, created_at, id);

            CREATE TABLE IF NOT EXISTS outbox (
                id uuid PRIMARY KEY,
                payload jsonb NOT NULL,
                created_at timestamptz NOT NULL DEFAULT now(),
                published_at timestamptz NULL
            );
            CREATE INDEX IF NOT EXISTS ix_outbox_unpublished
                ON outbox (created_at) WHERE published_at IS NULL;
            """,
            connection);
        await command.ExecuteNonQueryAsync(cancellationToken);

        await using var seedConversation = new NpgsqlCommand(
            """
            INSERT INTO conversations (id, customer_name, subject, status, created_at)
            VALUES
                ('CC2024568', 'An Nguyễn', 'Đơn hàng', 'Active', now() - interval '1 hour'),
                ('CC2024571', 'An Nguyễn', 'Kỹ thuật', 'Waiting', now() - interval '30 minutes'),
                ('CC2024528', 'An Nguyễn', 'Lịch sử hỗ trợ', 'Closed', now() - interval '1 day')
            ON CONFLICT (id) DO NOTHING
            """,
            connection);
        await seedConversation.ExecuteNonQueryAsync(cancellationToken);

        await using var assignSeedAgents = new NpgsqlCommand(
            """
            UPDATE conversations
            SET assigned_agent = CASE
                WHEN id = 'CC2024568' THEN 'Nhân viên hỗ trợ'
                WHEN id = 'CC2024528' THEN 'Nhân viên hỗ trợ'
                ELSE assigned_agent
            END
            WHERE id IN ('CC2024568', 'CC2024528')
            """,
            connection);
        await assignSeedAgents.ExecuteNonQueryAsync(cancellationToken);

        await using var seedMessages = new NpgsqlCommand(
            """
            INSERT INTO messages (id, conversation_id, sender, text, created_at)
            SELECT seed.id, 'CC2024568', seed.sender, seed.text, seed.created_at
            FROM (VALUES
                ('10000000-0000-0000-0000-000000000001'::uuid, 'agent', 'Xin chào An! CareConnect có thể hỗ trợ gì cho bạn hôm nay?', now() - interval '10 minutes'),
                ('10000000-0000-0000-0000-000000000002'::uuid, 'customer', 'Chào bạn. Tôi muốn hỏi về tình trạng đơn hàng của tôi.', now() - interval '9 minutes'),
                ('10000000-0000-0000-0000-000000000003'::uuid, 'agent', 'Bạn vui lòng cung cấp mã đơn hàng để tôi kiểm tra giúp nhé.', now() - interval '8 minutes'),
                ('10000000-0000-0000-0000-000000000004'::uuid, 'customer', 'Mã đơn hàng là #CC2024568', now() - interval '7 minutes'),
                ('10000000-0000-0000-0000-000000000005'::uuid, 'agent', 'Đơn hàng #CC2024568 của bạn đã được xác nhận và đang được đóng gói. Dự kiến giao trong ngày mai.', now() - interval '6 minutes')
            ) AS seed(id, sender, text, created_at)
            ON CONFLICT (id) DO NOTHING
            """,
            connection);
        await seedMessages.ExecuteNonQueryAsync(cancellationToken);

        await using var seedTechnicalMessages = new NpgsqlCommand(
            """
            INSERT INTO messages (id, conversation_id, sender, text, created_at)
            SELECT seed.id, 'CC2024571', seed.sender, seed.text, seed.created_at
            FROM (VALUES
                ('10000000-0000-0000-0000-000000000011'::uuid, 'agent', 'Xin chào An! Mình là kỹ thuật viên CareConnect. Bạn đang gặp lỗi gì?', now() - interval '25 minutes'),
                ('10000000-0000-0000-0000-000000000012'::uuid, 'customer', 'Tôi không thể đăng nhập vào tài khoản.', now() - interval '24 minutes'),
                ('10000000-0000-0000-0000-000000000013'::uuid, 'agent', 'Bạn thử tải lại trang và kiểm tra kết nối mạng. Sau đó cho mình biết trình duyệt và thông báo lỗi hiển thị.', now() - interval '23 minutes')
            ) AS seed(id, sender, text, created_at)
            ON CONFLICT (id) DO NOTHING
            """,
            connection);
        await seedTechnicalMessages.ExecuteNonQueryAsync(cancellationToken);
    }
}

CREATE TABLE IF NOT EXISTS customers (
    id SERIAL PRIMARY KEY,
    full_name VARCHAR(150) NOT NULL,
    email VARCHAR(150) UNIQUE NOT NULL,
    created_at TIMESTAMPTZ NOT NULL DEFAULT NOW()
);

CREATE TABLE IF NOT EXISTS recipients (
    id SERIAL PRIMARY KEY,
    customer_id INT NOT NULL REFERENCES customers(id) ON DELETE CASCADE,
    full_name VARCHAR(150) NOT NULL,
    country_code CHAR(2) NOT NULL,
    account_reference VARCHAR(100) NOT NULL,
    created_at TIMESTAMPTZ NOT NULL DEFAULT NOW()
);

CREATE TABLE IF NOT EXISTS transfers (
    id SERIAL PRIMARY KEY,
    customer_id INT NOT NULL REFERENCES customers(id) ON DELETE RESTRICT,
    recipient_id INT NOT NULL REFERENCES recipients(id) ON DELETE RESTRICT,
    amount NUMERIC(12, 2) NOT NULL CHECK (amount >= 10.00 AND amount <= 1000.00),
    fee NUMERIC(12, 2) NOT NULL CHECK (fee >= 2.00),
    total NUMERIC(12, 2) NOT NULL CHECK (total >= 12.00),
    status VARCHAR(20) NOT NULL CHECK (status IN ('PENDING', 'PAID', 'FAILED', 'CANCELLED')),
    created_at TIMESTAMPTZ NOT NULL DEFAULT NOW()
);

INSERT INTO customers (full_name, email, created_at) VALUES
    ('Tariro Moyo', 'tariro@example.com', NOW() - INTERVAL '30 days'),
    ('Rudo Chikwanha', 'rudo@example.com', NOW() - INTERVAL '20 days'),
    ('Tinashe Ncube', 'tinashe@example.com', NOW() - INTERVAL '15 days'),
    ('Nyasha Dube', 'nyasha@example.com', NOW() - INTERVAL '10 days')
ON CONFLICT (email) DO NOTHING;

INSERT INTO recipients (customer_id, full_name, country_code, account_reference) VALUES
    (1, 'Kudzai Moyo', 'ZA', 'ZA-ACC-1001'),
    (1, 'Chipo Moyo', 'GB', 'GB-ACC-1002'),
    (2, 'Farai Chikwanha', 'US', 'US-ACC-2001'),
    (3, 'Tatenda Ncube', 'ZA', 'ZA-ACC-3001');

INSERT INTO transfers (customer_id, recipient_id, amount, fee, total, status, created_at) VALUES
    (1, 1, 100.00, 3.00, 103.00, 'PENDING',   NOW() - INTERVAL '3 hours'),
    (1, 2, 200.00, 6.00, 206.00, 'PENDING',   NOW() - INTERVAL '20 minutes'),
    (1, 1,  50.00, 2.00,  52.00, 'PAID',      NOW() - INTERVAL '2 days'),
    (1, 2, 500.00,15.00, 515.00, 'PAID',      NOW() - INTERVAL '5 days'),
    (2, 3,  20.00, 2.00,  22.00, 'PENDING',   NOW() - INTERVAL '90 minutes'),
    (2, 3, 150.00, 4.50, 154.50, 'PAID',      NOW() - INTERVAL '1 day'),
    (2, 3,  80.00, 2.40,  82.40, 'FAILED',    NOW() - INTERVAL '4 days'),
    (3, 4, 300.00, 9.00, 309.00, 'CANCELLED', NOW() - INTERVAL '6 days'),
    (3, 4,  66.67, 2.00,  68.67, 'PAID',      NOW() - INTERVAL '3 days'),
    (1, 1, 400.00,12.00, 412.00, 'PAID',      NOW() - INTERVAL '40 days');
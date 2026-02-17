-- PostgreSQL dump snippet for tests
SET statement_timeout = 0;

CREATE TABLE users (
    id integer PRIMARY KEY,
    email text,
    first_name text,
    last_name text
);

COPY users (id, email, first_name, last_name) FROM stdin;
1	alice@example.com	Alice	Smith
2	bob@example.com	Bob	Jones
\.

CREATE TABLE orders (
    id integer PRIMARY KEY,
    user_id integer REFERENCES users(id),
    notes text
);

COPY orders (id, user_id, notes) FROM stdin;
10	1	Secret note for Alice
20	2	Another note
\.

CREATE TABLE IF NOT EXISTS mission_runs (
    run_id CHAR(32) NOT NULL PRIMARY KEY,
    host_account_id VARCHAR(64) NOT NULL,
    mission_id TINYINT UNSIGNED NOT NULL,
    started_at DATETIME NOT NULL,
    finished_at DATETIME NULL,
    phase TINYINT UNSIGNED NULL,
    completed_objectives TINYINT UNSIGNED NULL,
    route_progress FLOAT NULL,
    INDEX ix_mission_runs_host (host_account_id)
);

CREATE TABLE IF NOT EXISTS mission_participants (
    run_id CHAR(32) NOT NULL,
    account_id VARCHAR(64) NOT NULL,
    joined_at DATETIME NOT NULL,
    PRIMARY KEY (run_id, account_id),
    CONSTRAINT fk_mission_participants_run FOREIGN KEY (run_id)
        REFERENCES mission_runs (run_id) ON DELETE CASCADE
);

CREATE TABLE IF NOT EXISTS mission_rewards (
    run_id CHAR(32) NOT NULL,
    account_id VARCHAR(64) NOT NULL,
    credits TINYINT UNSIGNED NOT NULL,
    level_awarded BOOLEAN NOT NULL,
    paid_at DATETIME NOT NULL,
    PRIMARY KEY (run_id, account_id),
    CONSTRAINT fk_mission_rewards_participant FOREIGN KEY (run_id, account_id)
        REFERENCES mission_participants (run_id, account_id) ON DELETE CASCADE
);

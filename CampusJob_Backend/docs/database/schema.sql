-- ============================================================================  
-- CAMPUSJOB (CJS) - FULL REVISED DATABASE SCHEMA (MySQL 8.0+)  
-- Date: 2026-12-14 | Status: SYNCED with EF Core ModelSnapshot (56 tables)  
-- Current schema: 56 application tables, including Portfolio creation idempotency.
-- IMPORTANT: CREATE schema for a NEW/EMPTY deployment; NOT a migration for live data.  
-- Decision 1: report.target_id required (polymorphic reference).  
-- Decision 2: application PER SHIFT; job_time_slots.vacancies authoritative.  
-- Decision 3: AI task state/retry persisted in ai_screening_tasks.  
-- Decision 4: concurrent OFFER / CONFIRM enforced in .NET transaction.  
-- Decision 7: 12-hour job offer; concurrent offers may overlap; one CONFIRMED shift  
--   cancels conflicting OFFERED and WITHDRAWS conflicting PENDING applications.  
-- Decision 8: interview scheduling is FUTURE SCOPE (no DB interview model).  
-- Decision 5: moderation_rules configures policy on external AI verdicts.  
-- Decision 6: role-based account-status authority enforced in .NET:  
--   MANAGER -> target roles JOBSEEKER, RECRUITER only;  
--   ADMIN -> target roles JOBSEEKER, RECRUITER, MANAGER (never ADMIN).  
-- Other existing schema definitions are preserved unless changes above require adaptation.  
-- ============================================================================

CREATE DATABASE IF NOT EXISTS campusjob

 CHARACTER SET utf8mb4

 COLLATE utf8mb4_0900_ai_ci;

USE campusjob;

-- 1. SECURITY & USERS

CREATE TABLE roles (

   id BIGINT AUTO_INCREMENT PRIMARY KEY,

   name VARCHAR(50) NOT NULL UNIQUE COMMENT 'Tên quyền: ADMIN, MANAGER, JOBSEEKER, RECRUITER'

) ENGINE=InnoDB;

-- Required reference data for registration and role-based authentication.
INSERT INTO roles (name) VALUES ('ADMIN'), ('MANAGER'), ('JOBSEEKER'), ('RECRUITER');

CREATE TABLE users (

   id VARCHAR(50) PRIMARY KEY,

   username VARCHAR(50) NOT NULL UNIQUE,

   email VARCHAR(100) NOT NULL UNIQUE,

   google_subject VARCHAR(255) NULL UNIQUE,

   password_hash VARCHAR(255) NULL,

   full_name VARCHAR(100) COMMENT 'Họ và tên đầy đủ',

   date_of_birth DATE NULL,

   phone_number VARCHAR(20),

   gender ENUM('MALE','FEMALE','OTHER') NULL,

   avatar_url VARCHAR(500) NULL,

   account_status ENUM('PENDING_VERIFICATION','ACTIVE','SUSPENDED','BLOCKED','DEACTIVATED') 

       NOT NULL DEFAULT 'PENDING_VERIFICATION' COMMENT 'Trạng thái tài khoản',

   email_verified_at DATETIME NULL,

   warning_count INT NOT NULL DEFAULT 0,

   next_warning_decay_at DATETIME(6) NULL,

   role_id BIGINT NOT NULL,

   created_at TIMESTAMP NOT NULL DEFAULT CURRENT_TIMESTAMP,

   updated_at TIMESTAMP NOT NULL DEFAULT CURRENT_TIMESTAMP ON UPDATE CURRENT_TIMESTAMP,

   KEY idx_users_warning_decay (next_warning_decay_at),

   CONSTRAINT fk_users_role FOREIGN KEY (role_id) REFERENCES roles(id) ON DELETE RESTRICT

) ENGINE=InnoDB;

-- 2. REFERENCE DATA

CREATE TABLE categories (

   id INT AUTO_INCREMENT PRIMARY KEY,

   name VARCHAR(100) NOT NULL UNIQUE,

   description TEXT NULL

) ENGINE=InnoDB;

CREATE TABLE skills (

   id BIGINT AUTO_INCREMENT PRIMARY KEY,

   name VARCHAR(100) NOT NULL UNIQUE,

   description VARCHAR(500) NULL

) ENGINE=InnoDB;

-- 3. PROFILES & WORKSPACE (FLAT MEDIA)

CREATE TABLE jobseeker (

   id VARCHAR(50) PRIMARY KEY,

   address VARCHAR(255) NULL,

   location POINT SRID 4326 NOT NULL COMMENT 'Tọa độ định vị chuẩn Google Maps',

   self_introduction TEXT NULL,

   profile_visibility ENUM('PUBLIC','HIDDEN') NOT NULL DEFAULT 'HIDDEN',

   published_at DATETIME NULL,

   CONSTRAINT fk_jobseeker_user FOREIGN KEY (id) REFERENCES users(id) ON DELETE CASCADE,

   SPATIAL INDEX idx_jobseeker_location (location)

) ENGINE=InnoDB;

CREATE TABLE recruiter (

   id VARCHAR(50) PRIMARY KEY,

   company_name VARCHAR(255) NOT NULL,

   company_address VARCHAR(255) NULL,

   location POINT SRID 4326 NOT NULL,

   description TEXT NULL,

   logo_url VARCHAR(500) NULL,

   website_url VARCHAR(500) NULL,

   contact_phone VARCHAR(30) NULL,

   contact_email VARCHAR(150) NULL,

   is_verified BOOLEAN NOT NULL DEFAULT FALSE,

   employer_type ENUM('INDIVIDUAL','HOUSEHOLD_STORE','ENTERPRISE') NULL,

   verification_status ENUM('UNVERIFIED','PENDING_REVIEW','VERIFIED','CHANGES_REQUESTED','REJECTED','REVOKED') NOT NULL DEFAULT 'UNVERIFIED',

   verified_employer_type ENUM('INDIVIDUAL','HOUSEHOLD_STORE','ENTERPRISE') NULL,

   verified_tax_code VARCHAR(20) NULL,

   citizen_id_hash VARCHAR(64) NULL,

   citizen_id_masked VARCHAR(20) NULL,

   citizen_id_encrypted VARCHAR(255) NULL,

   verified_full_name VARCHAR(100) NULL,

   cccd_expiry_date DATE NULL,

   verified_at DATETIME NULL,

   privacy_consent_at DATETIME NULL,

   UNIQUE KEY uq_recruiter_citizen_id_hash (citizen_id_hash),

   CONSTRAINT fk_recruiter_user FOREIGN KEY (id) REFERENCES users(id) ON DELETE CASCADE,

   SPATIAL INDEX idx_recruiter_location (location)

) ENGINE=InnoDB;

CREATE TABLE recruiter_verification_requests (
    id BIGINT AUTO_INCREMENT PRIMARY KEY,
    recruiter_id VARCHAR(50) NOT NULL,
    employer_type ENUM('INDIVIDUAL','HOUSEHOLD_STORE','ENTERPRISE') NOT NULL,
    status ENUM('UNVERIFIED','PENDING_REVIEW','VERIFIED','CHANGES_REQUESTED','REJECTED','REVOKED') NOT NULL,
    contact_person_name VARCHAR(150) NOT NULL,
    contact_person_role VARCHAR(100) NOT NULL,
    contact_phone VARCHAR(30) NOT NULL,
    contact_email VARCHAR(150) NOT NULL,
    workplace_address VARCHAR(255) NOT NULL,
    relation_to_job VARCHAR(150) NULL,
    recruitment_purpose TEXT NULL,
    social_profile_url VARCHAR(500) NULL,
    backup_contact_phone VARCHAR(30) NULL,
    citizen_id_masked_snapshot VARCHAR(20) NULL,
    store_name VARCHAR(255) NULL,
    owner_or_manager_name VARCHAR(150) NULL,
    household_tax_code VARCHAR(20) NULL,
    storefront_public_url VARCHAR(500) NULL,
    legal_company_name VARCHAR(255) NULL,
    brand_name VARCHAR(255) NULL,
    enterprise_tax_code VARCHAR(20) NULL,
    registered_hq_address VARCHAR(255) NULL,
    branch_address VARCHAR(255) NULL,
    legal_representative_name VARCHAR(150) NULL,
    company_website_url VARCHAR(500) NULL,
    privacy_consent_at_utc DATETIME(6) NOT NULL,
    submitted_at_utc DATETIME(6) NOT NULL,
    reviewed_by_manager_id VARCHAR(50) NULL,
    reviewed_at_utc DATETIME(6) NULL,
    review_notes TEXT NULL,
    rejection_reason TEXT NULL,
    version CHAR(36) NOT NULL,
    CONSTRAINT fk_rec_verif_recruiter FOREIGN KEY (recruiter_id) REFERENCES recruiter(id) ON DELETE CASCADE,
    CONSTRAINT fk_rec_verif_manager FOREIGN KEY (reviewed_by_manager_id) REFERENCES users(id) ON DELETE SET NULL,
    INDEX idx_rec_verif_recruiter_time (recruiter_id, submitted_at_utc),
    INDEX idx_rec_verif_status_time (status, submitted_at_utc)
) ENGINE=InnoDB;

CREATE TABLE recruiter_verification_documents (
    id BIGINT AUTO_INCREMENT PRIMARY KEY,
    verification_request_id BIGINT NOT NULL,
    document_type ENUM('BUSINESS_LICENSE','STOREFRONT_PHOTO','AUTHORIZATION_LETTER','REPRESENTATIVE_ID_CARD','OTHER_PROOF') NOT NULL,
    storage_reference VARCHAR(500) NOT NULL,
    original_file_name VARCHAR(255) NOT NULL,
    content_type VARCHAR(100) NOT NULL,
    file_size_bytes BIGINT NOT NULL,
    uploaded_at_utc DATETIME(6) NOT NULL,
    CONSTRAINT fk_rec_verif_doc_request FOREIGN KEY (verification_request_id) REFERENCES recruiter_verification_requests(id) ON DELETE CASCADE
) ENGINE=InnoDB;

CREATE TABLE jobseeker_skills (

   jobseeker_id VARCHAR(50) NOT NULL,

   skill_id BIGINT NOT NULL,

   proficiency_level ENUM('BEGINNER','INTERMEDIATE','ADVANCED') NULL,

   PRIMARY KEY (jobseeker_id, skill_id),

   CONSTRAINT fk_js_skill_js FOREIGN KEY (jobseeker_id) REFERENCES jobseeker(id) ON DELETE CASCADE,

   CONSTRAINT fk_js_skill_skill FOREIGN KEY (skill_id) REFERENCES skills(id) ON DELETE CASCADE

) ENGINE=InnoDB;

CREATE TABLE jobseeker_cv (

   id BIGINT AUTO_INCREMENT PRIMARY KEY,

   jobseeker_id VARCHAR(50) NOT NULL UNIQUE,

   file_url VARCHAR(500) NOT NULL COMMENT 'Link Cloudinary/S3 của file PDF',

   original_file_name VARCHAR(255) NULL,

   uploaded_at DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP,

   CONSTRAINT fk_cv_jobseeker FOREIGN KEY (jobseeker_id) REFERENCES jobseeker(id) ON DELETE CASCADE

) ENGINE=InnoDB;

CREATE TABLE jobseeker_portfolio_media (

   id BIGINT AUTO_INCREMENT PRIMARY KEY,

   jobseeker_id VARCHAR(50) NOT NULL,

   media_type ENUM('IMAGE','VIDEO','LINK') NOT NULL,

   media_url VARCHAR(500) NOT NULL,

   caption VARCHAR(500) NULL,

   display_order INT NOT NULL DEFAULT 0,

   CONSTRAINT fk_portfolio_media_js FOREIGN KEY (jobseeker_id) REFERENCES jobseeker(id) ON DELETE CASCADE

) ENGINE=InnoDB;

CREATE TABLE jobseeker_portfolio_idempotency (
    id BIGINT AUTO_INCREMENT PRIMARY KEY,
    jobseeker_id VARCHAR(50) NOT NULL,
    operation_type ENUM('LINK','FILE') NOT NULL,
    idempotency_key VARCHAR(128) NOT NULL,
    request_fingerprint CHAR(64) NOT NULL,
    media_id BIGINT NOT NULL,
    response_media_type ENUM('IMAGE','VIDEO','LINK') NOT NULL,
    response_media_url VARCHAR(500) NOT NULL,
    response_caption VARCHAR(500) NULL,
    response_display_order INT NOT NULL,
    created_at DATETIME(6) NOT NULL,
    CONSTRAINT fk_portfolio_idempotency_js FOREIGN KEY (jobseeker_id) REFERENCES jobseeker(id) ON DELETE CASCADE,
    UNIQUE KEY uq_portfolio_idempotency_owner_op_key (jobseeker_id, operation_type, idempotency_key)
) ENGINE=InnoDB;

-- 4. RECOMMENDATION PREFERENCES

CREATE TABLE jobseeker_work_experiences (
    id BIGINT AUTO_INCREMENT PRIMARY KEY,
    jobseeker_id VARCHAR(50) NOT NULL,
    role VARCHAR(150) NOT NULL,
    organization VARCHAR(200) NOT NULL,
    employment_type ENUM('FULL_TIME','PART_TIME','INTERNSHIP','VOLUNTEER','OTHER') NOT NULL,
    start_date DATE NOT NULL,
    end_date DATE NULL,
    is_current BOOLEAN NOT NULL,
    recurring_shift VARCHAR(500) NULL,
    description VARCHAR(2000) NULL,
    created_at_utc DATETIME(6) NOT NULL,
    updated_at_utc DATETIME(6) NOT NULL,
    version CHAR(36) CHARACTER SET ascii COLLATE ascii_general_ci NOT NULL,
    CONSTRAINT ck_work_experience_period CHECK (
        (is_current = 1 AND end_date IS NULL) OR (is_current = 0 AND end_date IS NOT NULL AND end_date >= start_date)
    ),
    CONSTRAINT fk_work_experience_jobseeker FOREIGN KEY (jobseeker_id) REFERENCES jobseeker(id) ON DELETE CASCADE,
    INDEX ix_work_experience_owner_order (jobseeker_id, is_current, start_date, id)
) ENGINE=InnoDB;

CREATE TABLE jobseeker_work_experience_evidence (
    id BIGINT AUTO_INCREMENT PRIMARY KEY,
    work_experience_id BIGINT NOT NULL,
    storage_reference VARCHAR(500) NOT NULL,
    original_file_name VARCHAR(255) NOT NULL,
    content_type VARCHAR(50) NOT NULL,
    uploaded_at_utc DATETIME(6) NOT NULL,
    CONSTRAINT fk_experience_evidence_experience FOREIGN KEY (work_experience_id) REFERENCES jobseeker_work_experiences(id) ON DELETE CASCADE,
    INDEX IX_jobseeker_work_experience_evidence_work_experience_id (work_experience_id)
) ENGINE=InnoDB;

CREATE TABLE work_experience_evidence_cleanup (
    id BIGINT AUTO_INCREMENT PRIMARY KEY,
    owner_id VARCHAR(50) NOT NULL,
    work_experience_id BIGINT NOT NULL,
    storage_reference VARCHAR(500) NOT NULL,
    attempts INT NOT NULL,
    next_attempt_at_utc DATETIME(6) NOT NULL,
    INDEX ix_experience_cleanup_due (next_attempt_at_utc)
) ENGINE=InnoDB;

CREATE TABLE jobseeker_preferences (

   jobseeker_id VARCHAR(50) PRIMARY KEY,

   expected_salary_min DECIMAL(12,2) NULL,

   max_distance_km DECIMAL(6,2) NOT NULL DEFAULT 10.00,

   weight_distance DECIMAL(4,2) NOT NULL DEFAULT 1.00,

   weight_salary DECIMAL(4,2) NOT NULL DEFAULT 1.00,

   weight_category DECIMAL(4,2) NOT NULL DEFAULT 1.00,

   weight_schedule DECIMAL(4,2) NOT NULL DEFAULT 1.00,

   high_match_alert_enabled BOOLEAN NOT NULL DEFAULT FALSE,

   high_match_alert_threshold INT NOT NULL DEFAULT 80,

   CONSTRAINT fk_pref_jobseeker FOREIGN KEY (jobseeker_id) REFERENCES jobseeker(id) ON DELETE CASCADE

) ENGINE=InnoDB;

CREATE TABLE jobseeker_preferred_categories (

   jobseeker_id VARCHAR(50) NOT NULL,

   category_id INT NOT NULL,

   PRIMARY KEY (jobseeker_id, category_id),

   CONSTRAINT fk_pref_cat_js FOREIGN KEY (jobseeker_id) REFERENCES jobseeker(id) ON DELETE CASCADE,

   CONSTRAINT fk_pref_cat_cat FOREIGN KEY (category_id) REFERENCES categories(id) ON DELETE CASCADE

) ENGINE=InnoDB;

-- 5. SCHEDULES & TIME CONFLICT MANAGEMENT

CREATE TABLE time_slots (

   id BIGINT AUTO_INCREMENT PRIMARY KEY,

   start_time TIME NOT NULL,

   end_time TIME NOT NULL,

   UNIQUE KEY uq_time_slot (start_time, end_time),

   CHECK (start_time < end_time)

) ENGINE=InnoDB;

CREATE TABLE jobseeker_schedules (

   id BIGINT AUTO_INCREMENT PRIMARY KEY,

   jobseeker_id VARCHAR(50) NOT NULL,

   day_of_week ENUM('MONDAY','TUESDAY','WEDNESDAY','THURSDAY','FRIDAY','SATURDAY','SUNDAY') NOT NULL,

   UNIQUE KEY uq_js_schedule_day (jobseeker_id, day_of_week),

   CONSTRAINT fk_sched_js FOREIGN KEY (jobseeker_id) REFERENCES jobseeker(id) ON DELETE CASCADE

) ENGINE=InnoDB;

CREATE TABLE jobseeker_busy_slots (

   schedule_id BIGINT NOT NULL,

   time_slot_id BIGINT NOT NULL,

   PRIMARY KEY (schedule_id, time_slot_id),

   CONSTRAINT fk_busy_sched FOREIGN KEY (schedule_id) REFERENCES jobseeker_schedules(id) ON DELETE CASCADE,

   CONSTRAINT fk_busy_slot FOREIGN KEY (time_slot_id) REFERENCES time_slots(id) ON DELETE CASCADE

) ENGINE=InnoDB;

CREATE TABLE jobseeker_specific_busy_dates (

   id BIGINT AUTO_INCREMENT PRIMARY KEY,

   jobseeker_id VARCHAR(50) NOT NULL,

   busy_date DATE NOT NULL COMMENT 'Ngày bận đột xuất (YYYY-MM-DD)',

   time_slot_id BIGINT NOT NULL,

   note VARCHAR(255) NULL,

   CONSTRAINT fk_spec_busy_js FOREIGN KEY (jobseeker_id) REFERENCES jobseeker(id) ON DELETE CASCADE,

   CONSTRAINT fk_spec_busy_ts FOREIGN KEY (time_slot_id) REFERENCES time_slots(id) ON DELETE RESTRICT

) ENGINE=InnoDB;

-- 6. JOBS & CUSTOM CRITERIA

CREATE TABLE jobs (  
    id BIGINT AUTO_INCREMENT PRIMARY KEY,  
    recruiter_id VARCHAR(50) NOT NULL,  
    category_id INT NOT NULL,  
    title VARCHAR(150) NOT NULL,  
    description TEXT NOT NULL,  
    requirements TEXT NULL,  
    cover_image_url VARCHAR(2048) NULL,  
    -- REVISED: capacity is managed per job_time_slots.vacancies, not jobs.vacancies.  
    urgent BOOLEAN NOT NULL DEFAULT FALSE,  
    address VARCHAR(255) NOT NULL,  
    location POINT SRID 4326 NOT NULL,  
    province_code VARCHAR(4) NULL,
    ward_code VARCHAR(8) NULL,
    legacy_district_code VARCHAR(8) NULL,
    area_resolved_by ENUM('UNRESOLVED','POLYGON','REVERSE_GEOCODE','TEXT_MATCH','MANUAL') NOT NULL DEFAULT 'UNRESOLVED',
    location_source ENUM('LEGACY_UNVERIFIED','RECRUITER_CONFIRMED_PIN','GEOCODED_ADDRESS','FALLBACK_COORDINATE') NOT NULL DEFAULT 'LEGACY_UNVERIFIED',
    location_confirmed_at_utc DATETIME NULL,
    job_type VARCHAR(30) NOT NULL DEFAULT 'SPECIFIC_SHIFT',
    vacancies INT NOT NULL DEFAULT 1,
    deadline DATETIME NULL,
    is_remote BOOLEAN NOT NULL DEFAULT FALSE,
    salary DECIMAL(12,2) NOT NULL,
    salary_type VARCHAR(20) NOT NULL DEFAULT 'HOURLY',  -- HOURLY | SHIFT | DAILY | MONTHLY | PROJECT
    job_status ENUM('DRAFT','OPEN','CLOSED','EXPIRED') NOT NULL DEFAULT 'DRAFT',  
    is_hidden BOOLEAN NOT NULL DEFAULT FALSE,  
    ai_moderation_status ENUM('PENDING','APPROVED','FLAGGED','REJECTED') NOT NULL DEFAULT 'PENDING',  
    ai_confidence_score DECIMAL(5,2) NULL,  
    ai_moderation_result_json JSON NULL,
    manager_moderation_status ENUM('NOT_REQUIRED','PENDING','APPROVED','REJECTED','CHANGES_REQUESTED') NOT NULL DEFAULT 'NOT_REQUIRED',  
    version CHAR(36) NOT NULL,
    view_count INT NOT NULL DEFAULT 0,
    featured_score DOUBLE NOT NULL DEFAULT 0,
    featured_score_updated_at DATETIME NULL,
    created_at TIMESTAMP NOT NULL DEFAULT CURRENT_TIMESTAMP,  
    expired_at DATETIME NULL,  
    CONSTRAINT fk_jobs_recruiter FOREIGN KEY (recruiter_id) REFERENCES recruiter(id) ON DELETE RESTRICT,  
    CONSTRAINT fk_jobs_category FOREIGN KEY (category_id) REFERENCES categories(id) ON DELETE RESTRICT,  
    SPATIAL INDEX idx_jobs_location (location),
    INDEX idx_jobs_province_code (province_code),
    INDEX idx_jobs_ward_code (ward_code),
    INDEX idx_jobs_legacy_district_code (legacy_district_code),
    INDEX idx_jobs_location_source (location_source),
    INDEX idx_jobs_created_at (created_at),
    INDEX idx_jobs_featured_score (featured_score),
    INDEX idx_jobs_status_expired (job_status, expired_at)
) ENGINE=InnoDB;

CREATE TABLE job_time_slots (  
    id BIGINT AUTO_INCREMENT PRIMARY KEY,  
    job_id BIGINT NOT NULL,  
    work_date DATE NOT NULL,  
    start_time TIME NOT NULL,  
    end_time TIME NOT NULL,  
    vacancies INT NOT NULL COMMENT 'Independent capacity of this exact shift',  
    CONSTRAINT fk_jts_job FOREIGN KEY (job_id) REFERENCES jobs(id) ON DELETE CASCADE,  
    -- Compound referenced key ensures applications.job_id matches the selected shift's job.  
    UNIQUE KEY uq_shift_id_job (id, job_id),  
    INDEX idx_shift_job_date (job_id, work_date, start_time),  
    CONSTRAINT chk_shift_time CHECK (start_time <> end_time),
    CONSTRAINT chk_shift_vacancies CHECK (vacancies > 0)  
) ENGINE=InnoDB;

CREATE TABLE job_recurring_shifts (
    id BIGINT AUTO_INCREMENT PRIMARY KEY,
    job_id BIGINT NOT NULL,
    shift_name VARCHAR(100) NOT NULL,
    days_of_week VARCHAR(50) NOT NULL,
    start_time TIME NOT NULL,
    end_time TIME NOT NULL,
    start_date DATE NOT NULL,
    end_date DATE NOT NULL,
    vacancies INT NOT NULL DEFAULT 1,
    created_at_utc DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP,
    CONSTRAINT fk_recurring_shifts_job FOREIGN KEY (job_id) REFERENCES jobs(id) ON DELETE CASCADE,
    INDEX idx_recurring_shifts_job_id (job_id),
    CONSTRAINT chk_recurring_shift_time CHECK (start_time <> end_time),
    CONSTRAINT chk_recurring_shift_dates CHECK (start_date <= end_date),
    CONSTRAINT chk_recurring_shift_vacancies CHECK (vacancies > 0)
) ENGINE=InnoDB;

CREATE TABLE job_candidate_criteria (

   id BIGINT AUTO_INCREMENT PRIMARY KEY,

   job_id BIGINT NOT NULL,

   criterion_name VARCHAR(150) NOT NULL COMMENT 'VD: Bằng TOEIC',

   criterion_value VARCHAR(500) NOT NULL COMMENT 'VD: Điểm > 800',

   is_required BOOLEAN NOT NULL DEFAULT FALSE,

   CONSTRAINT fk_job_criteria_job FOREIGN KEY (job_id) REFERENCES jobs(id) ON DELETE CASCADE

) ENGINE=InnoDB;

-- 7. APPLICATIONS, SAVED JOBS & AI SCREENING RESULTS

CREATE TABLE applications (  
    id BIGINT AUTO_INCREMENT PRIMARY KEY,  
    jobseeker_id VARCHAR(50) NOT NULL,  
    job_id BIGINT NOT NULL,  
    job_time_slot_id BIGINT NULL COMMENT 'Targets a shift, a recurring shift group, or whole job',  
    job_recurring_shift_id BIGINT NULL COMMENT 'Targets a specific recurring shift group',  
    status ENUM(  
        'PENDING','OFFERED','CONFIRMED','DECLINED','OFFER_EXPIRED',  
        'CANCELLED_CONFLICT','REJECTED','WITHDRAWN','COMPLETED','NO_SHOW'  
    ) NOT NULL DEFAULT 'PENDING',  
    cover_letter TEXT NULL,  
    cv_snapshot_url VARCHAR(500) NULL,  
    ai_consent_at DATETIME NULL COMMENT 'Seeker allowed AI screening; NULL means AI must not read the profile',  
    ai_consent_version VARCHAR(20) NULL,  
    applied_at TIMESTAMP NOT NULL DEFAULT CURRENT_TIMESTAMP,  
    offered_at DATETIME NULL,  
    offer_expires_at DATETIME NULL,  
    responded_at DATETIME NULL,  
    confirmed_at DATETIME NULL,  
    completed_at DATETIME NULL,  
    status_reason VARCHAR(100) NULL COMMENT 'E.g. AUTO_WITHDRAWN_CONFLICT / OFFER_DECLINED / OFFER_TIMED_OUT',  
    updated_at DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP ON UPDATE CURRENT_TIMESTAMP,  
    CONSTRAINT fk_app_js FOREIGN KEY (jobseeker_id) REFERENCES jobseeker(id) ON DELETE RESTRICT,  
    CONSTRAINT fk_app_job FOREIGN KEY (job_id) REFERENCES jobs(id) ON DELETE RESTRICT,  
    CONSTRAINT fk_app_shift_job FOREIGN KEY (job_time_slot_id, job_id)  
        REFERENCES job_time_slots(id, job_id) ON DELETE RESTRICT,  
    CONSTRAINT fk_app_recurring_shift FOREIGN KEY (job_recurring_shift_id) REFERENCES job_recurring_shifts(id) ON DELETE SET NULL,  
    INDEX idx_app_recurring_shift (job_recurring_shift_id),  
    UNIQUE KEY uq_app_jobseeker_shift (jobseeker_id, job_time_slot_id),  
    INDEX idx_app_shift_status_expires (job_time_slot_id,status,offer_expires_at),  
    INDEX idx_app_job_status (job_id,status),  
    INDEX idx_app_seeker_status (jobseeker_id,status),  
    INDEX idx_app_offer_expiry (status,offer_expires_at),  
    CONSTRAINT chk_application_offer_timing CHECK (  
        offer_expires_at IS NULL OR offered_at IS NULL OR offer_expires_at > offered_at  
    )  
) ENGINE=InnoDB;

-- Hai đơn ứng tuyển được ghép thành hai ca trong ngày. Không lưu ngày, thứ hay tọa độ.
CREATE TABLE shift_pairs (
    id BIGINT AUTO_INCREMENT PRIMARY KEY,
    jobseeker_id VARCHAR(50) NOT NULL,
    primary_application_id BIGINT NOT NULL,
    secondary_application_id BIGINT NOT NULL,
    rest_minutes INT NOT NULL DEFAULT 15,
    secondary_reminder_enabled BOOLEAN NOT NULL DEFAULT FALSE,
    primary_leave_at DATETIME NULL,
    secondary_leave_at DATETIME NULL,
    primary_outcome_notified_at DATETIME NULL,
    secondary_outcome_notified_at DATETIME NULL,
    created_at DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP,
    updated_at DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP,
    CONSTRAINT fk_shift_pair_seeker FOREIGN KEY (jobseeker_id) REFERENCES jobseeker(id) ON DELETE CASCADE,
    CONSTRAINT fk_shift_pair_primary FOREIGN KEY (primary_application_id) REFERENCES applications(id) ON DELETE CASCADE,
    CONSTRAINT fk_shift_pair_secondary FOREIGN KEY (secondary_application_id) REFERENCES applications(id) ON DELETE CASCADE,
    UNIQUE KEY uq_shift_pair_secondary (secondary_application_id),
    KEY idx_shift_pair_primary (primary_application_id),
    KEY idx_shift_pair_seeker (jobseeker_id),
    CONSTRAINT chk_shift_pair_rest CHECK (rest_minutes IN (0, 15, 30, 60))
) ENGINE=InnoDB;

-- Append-only application status audit trail. Actor NULL denotes background/system action.  
CREATE TABLE application_status_history (  
    id BIGINT AUTO_INCREMENT PRIMARY KEY,  
    application_id BIGINT NOT NULL,  
    actor_user_id VARCHAR(50) NULL,  
    old_status VARCHAR(32) NULL,  
    new_status VARCHAR(32) NOT NULL,  
    reason_code VARCHAR(100) NULL,  
    details VARCHAR(1000) NULL,  
    created_at DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP,  
    CONSTRAINT fk_app_history_application FOREIGN KEY (application_id) REFERENCES applications(id) ON DELETE CASCADE,  
    CONSTRAINT fk_app_history_actor FOREIGN KEY (actor_user_id) REFERENCES users(id) ON DELETE SET NULL,  
    INDEX idx_app_history_app_time (application_id,created_at)  
) ENGINE=InnoDB;

CREATE TABLE saved_job (

   jobseeker_id VARCHAR(50) NOT NULL,

   job_id BIGINT NOT NULL,

   saved_at DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP,

   PRIMARY KEY (jobseeker_id, job_id),

   CONSTRAINT fk_saved_js FOREIGN KEY (jobseeker_id) REFERENCES jobseeker(id) ON DELETE CASCADE,

   CONSTRAINT fk_saved_job FOREIGN KEY (job_id) REFERENCES jobs(id) ON DELETE CASCADE

) ENGINE=InnoDB;

-- ===== NEW: ASYNCHRONOUS AI SCREENING TASKS =====  
-- The application remains PENDING during AI evaluation: task status is independent.  
CREATE TABLE ai_screening_tasks (  
    id BIGINT AUTO_INCREMENT PRIMARY KEY,  
    application_id BIGINT NOT NULL,  
    status ENUM('PENDING','PROCESSING','COMPLETED','FAILED','MANUAL_REVIEW') NOT NULL DEFAULT 'PENDING',  
    retry_count INT NOT NULL DEFAULT 0,  
    next_retry_at DATETIME NULL,  
    worker_id VARCHAR(100) NULL,  
    locked_until DATETIME NULL,  
    last_error VARCHAR(1000) NULL COMMENT 'Sanitized error, never raw CV/PII',  
    created_at DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP,  
    started_at DATETIME NULL,  
    completed_at DATETIME NULL,  
    updated_at DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP ON UPDATE CURRENT_TIMESTAMP,  
    CONSTRAINT fk_ai_task_application FOREIGN KEY (application_id)  
        REFERENCES applications(id) ON DELETE CASCADE,  
    UNIQUE KEY uq_ai_task_application (application_id),  
    INDEX idx_ai_task_pickup (status, next_retry_at, locked_until),  
    CONSTRAINT chk_ai_task_retry CHECK (retry_count >= 0)  
) ENGINE=InnoDB;

CREATE TABLE candidate_scoring_settings (
    id INT NOT NULL PRIMARY KEY,
    required_weight INT NOT NULL,
    preferred_weight INT NOT NULL,
    priority_review_threshold INT NOT NULL,
    enforce_required_criteria BOOLEAN NOT NULL,
    general_criterion_pass_threshold INT NOT NULL DEFAULT 60,
    CONSTRAINT chk_candidate_scoring_singleton CHECK (id = 1)
) ENGINE=InnoDB;

INSERT INTO candidate_scoring_settings
    (id, required_weight, preferred_weight, priority_review_threshold, enforce_required_criteria, general_criterion_pass_threshold)
VALUES (1, 2, 1, 70, TRUE, 60);

CREATE TABLE application_criteria_results (

   id BIGINT AUTO_INCREMENT PRIMARY KEY,

   application_id BIGINT NOT NULL,

   criterion_id BIGINT NOT NULL,

   match_status ENUM('MATCH', 'NO_MATCH', 'UNKNOWN') NOT NULL COMMENT 'Kết quả AI đánh giá',

   match_percentage DECIMAL(5,2) NULL COMMENT 'Điểm phù hợp theo tiêu chí (0–100)',

   ai_reason VARCHAR(1000) NULL,

   evaluated_at DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP,

   CONSTRAINT fk_ai_res_app FOREIGN KEY (application_id) REFERENCES applications(id) ON DELETE CASCADE,

   CONSTRAINT fk_ai_res_criteria FOREIGN KEY (criterion_id) REFERENCES job_candidate_criteria(id) ON DELETE CASCADE,

   UNIQUE KEY uq_app_criteria (application_id, criterion_id)

) ENGINE=InnoDB;

CREATE TABLE review (

   id BIGINT AUTO_INCREMENT PRIMARY KEY,

   application_id BIGINT NOT NULL,

   recruiter_id VARCHAR(50) NOT NULL,

   jobseeker_id VARCHAR(50) NOT NULL,

   rating TINYINT NOT NULL,

   comment TEXT NULL,

   is_hidden BOOLEAN NOT NULL DEFAULT FALSE,

   created_at DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP,

   CONSTRAINT fk_rev_app FOREIGN KEY (application_id) REFERENCES applications(id) ON DELETE RESTRICT,

   UNIQUE KEY uq_rev_app (application_id),

   CHECK (rating BETWEEN 1 AND 5)

) ENGINE=InnoDB;

-- 8. MONETIZATION & PAYOS

CREATE TABLE package (

   id BIGINT AUTO_INCREMENT PRIMARY KEY,

   name VARCHAR(255) NOT NULL,

   price DECIMAL(12,2) NOT NULL,

   normal_post_limit INT NULL,

   urgent_post_limit INT NULL,

   description VARCHAR(500) NULL,



   is_active BOOLEAN NOT NULL DEFAULT TRUE

) ENGINE=InnoDB;

CREATE TABLE recruiter_package_purchase (

   id BIGINT AUTO_INCREMENT PRIMARY KEY,

   recruiter_id VARCHAR(50) NOT NULL,

   package_id BIGINT NOT NULL,

   order_code BIGINT NOT NULL UNIQUE COMMENT 'Mã đơn hàng PayOS',

   payment_status ENUM('PENDING','PAID','CANCELLED','FAILED') NOT NULL DEFAULT 'PENDING',

   price_paid DECIMAL(12,2) NOT NULL,

   purchased_at DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP,

   CONSTRAINT fk_purch_recruiter FOREIGN KEY (recruiter_id) REFERENCES recruiter(id) ON DELETE RESTRICT,

   CONSTRAINT fk_purch_pkg FOREIGN KEY (package_id) REFERENCES package(id) ON DELETE RESTRICT

) ENGINE=InnoDB;

CREATE TABLE payment_events (

   id BIGINT AUTO_INCREMENT PRIMARY KEY,

   purchase_id BIGINT NOT NULL,

   provider_event_id VARCHAR(255) NOT NULL UNIQUE COMMENT 'Chống trùng lặp Webhook',

   payload JSON NOT NULL,

   processed BOOLEAN NOT NULL DEFAULT FALSE,

   created_at DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP,

   CONSTRAINT fk_pe_purchase FOREIGN KEY (purchase_id) REFERENCES recruiter_package_purchase(id) ON DELETE CASCADE

) ENGINE=InnoDB;

CREATE TABLE recruiter_quotas (

   recruiter_id VARCHAR(50) PRIMARY KEY,

   normal_posts_remaining INT NOT NULL DEFAULT 0,

   urgent_posts_remaining INT NOT NULL DEFAULT 0,

   CONSTRAINT fk_quota_recruiter FOREIGN KEY (recruiter_id) REFERENCES recruiter(id) ON DELETE CASCADE

) ENGINE=InnoDB;

CREATE TABLE recruiter_quota_ledger (

   id BIGINT AUTO_INCREMENT PRIMARY KEY,

   recruiter_id VARCHAR(50) NOT NULL,

   purchase_id BIGINT NULL COMMENT 'Liên kết để biết quota này thuộc về hóa đơn mua gói nào',

   job_id BIGINT NULL,

   quota_type ENUM('NORMAL','URGENT') NOT NULL,

   quantity_change INT NOT NULL,

   reason ENUM('PACKAGE_PURCHASE','JOB_POSTED','JOB_REJECTED_REFUND') NOT NULL,

   created_at DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP,

   CONSTRAINT fk_ql_recruiter FOREIGN KEY (recruiter_id) REFERENCES recruiter(id) ON DELETE RESTRICT,

   CONSTRAINT fk_ql_purchase FOREIGN KEY (purchase_id) REFERENCES recruiter_package_purchase(id) ON DELETE RESTRICT

) ENGINE=InnoDB;

-- 9. COMMUNITY & INTERACTIONS

CREATE TABLE posts (

   id BIGINT AUTO_INCREMENT PRIMARY KEY,

   user_id VARCHAR(50) NOT NULL,

   content TEXT NOT NULL,

   type ENUM('EXPERIENCE','TIP','WARNING') NOT NULL,

   moderation_status ENUM('NOT_ANALYZED','PASSED','FLAGGED','PENDING_REVIEW','HIDDEN') NOT NULL DEFAULT 'NOT_ANALYZED',

   ai_confidence_score DECIMAL(5,2) NULL,

   ai_moderation_result_json JSON NULL,

   is_hidden BOOLEAN NOT NULL DEFAULT FALSE,

   created_at TIMESTAMP NOT NULL DEFAULT CURRENT_TIMESTAMP,

   CONSTRAINT fk_posts_user FOREIGN KEY (user_id) REFERENCES users(id) ON DELETE RESTRICT

) ENGINE=InnoDB;

CREATE TABLE post_comments (

   id BIGINT AUTO_INCREMENT PRIMARY KEY,

   post_id BIGINT NOT NULL,

   user_id VARCHAR(50) NOT NULL,

   content TEXT NOT NULL,

   is_deleted BOOLEAN NOT NULL DEFAULT FALSE,

   created_at TIMESTAMP NOT NULL DEFAULT CURRENT_TIMESTAMP,

   CONSTRAINT fk_comment_post FOREIGN KEY (post_id) REFERENCES posts(id) ON DELETE CASCADE,

   CONSTRAINT fk_comment_user FOREIGN KEY (user_id) REFERENCES users(id) ON DELETE RESTRICT

) ENGINE=InnoDB;

CREATE TABLE post_likes (

   post_id BIGINT NOT NULL,

   user_id VARCHAR(50) NOT NULL,

   created_at DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP,

   PRIMARY KEY (post_id, user_id),

   CONSTRAINT fk_like_post FOREIGN KEY (post_id) REFERENCES posts(id) ON DELETE CASCADE,

   CONSTRAINT fk_like_user FOREIGN KEY (user_id) REFERENCES users(id) ON DELETE CASCADE

) ENGINE=InnoDB;

-- 10. SYSTEM LOGS, REPORTS & OPERATIONS

CREATE TABLE report (  
    id BIGINT AUTO_INCREMENT PRIMARY KEY,  
    reporter_id VARCHAR(50) NOT NULL,  
    target_type ENUM('USER','JOB','APPLICATION','REVIEW','POST','COMMENT') NOT NULL,  
    target_id VARCHAR(50) NOT NULL COMMENT 'Polymorphic ID; .NET must validate target_type+ID',  
    reason TEXT NOT NULL,  
    evidence_images_json JSON NULL COMMENT 'JSON array of evidence image URLs uploaded by reporter',
    status ENUM('PENDING','IN_REVIEW','ACCEPTED','REJECTED','RESOLVED') NOT NULL DEFAULT 'PENDING',  
    created_at DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP,  
    CONSTRAINT fk_report_reporter FOREIGN KEY (reporter_id) REFERENCES users(id) ON DELETE RESTRICT,  
    INDEX idx_report_target (target_type, target_id),  
    INDEX idx_report_status (status, created_at),
    INDEX idx_report_created_at (created_at)
) ENGINE=InnoDB;

-- Complete Vietnam calendar days only; a missing row must be calculated from source data.
CREATE TABLE daily_analytics_snapshots (
    stats_date DATE NOT NULL PRIMARY KEY,
    jobs_created BIGINT NOT NULL,
    reports_created BIGINT NOT NULL,
    calculated_at_utc DATETIME(6) NOT NULL
) ENGINE=InnoDB;

CREATE TABLE notification (

   id BIGINT AUTO_INCREMENT PRIMARY KEY,

   user_id VARCHAR(50) NOT NULL,

     source_event_key VARCHAR(160) COLLATE utf8mb4_bin NULL,

     source_event_type VARCHAR(80) NULL,

     source_application_id BIGINT NULL,

   notification_type VARCHAR(50) NOT NULL,

   title VARCHAR(255) NOT NULL,

   content TEXT NOT NULL,

   payload JSON NULL,

   is_read BOOLEAN NOT NULL DEFAULT FALSE,

   created_at DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP,

     UNIQUE KEY uq_notification_source_event (source_event_key),

     CONSTRAINT fk_notification_user FOREIGN KEY (user_id) REFERENCES users(id) ON DELETE CASCADE

) ENGINE=InnoDB;

-- Durable notification events; commit with state changes, dispatch after commit.  
-- Existing notification table stores in-app notifications for each target user.  
CREATE TABLE notification_outbox (  
    id BIGINT AUTO_INCREMENT PRIMARY KEY,  
    event_key VARCHAR(160) COLLATE utf8mb4_bin NOT NULL UNIQUE COMMENT 'Stable deduplication key',
    event_type VARCHAR(80) NOT NULL,  
    recipient_user_id VARCHAR(50) NOT NULL,  
    application_id BIGINT NULL,  
    notification_id BIGINT NULL,
    payload_version INT NOT NULL DEFAULT 0 COMMENT '0 = legacy review required; 1 = linked display snapshot',
    notification_type VARCHAR(50) NULL,
    title VARCHAR(255) NULL,
    content TEXT NULL,
    payload JSON NOT NULL COMMENT 'Use minimal metadata, no raw CV or sensitive details',  
    delivery_status ENUM('PENDING','PROCESSING','SENT','FAILED') NOT NULL DEFAULT 'PENDING',  
    attempt_count INT NOT NULL DEFAULT 0,  
    next_attempt_at DATETIME NULL,  
    delivered_at DATETIME NULL,  
    last_error VARCHAR(1000) NULL,  
    claim_token VARCHAR(64) NULL,
    claimed_until DATETIME NULL,
    realtime_delivered_at DATETIME NULL,
    email_delivered_at DATETIME NULL,
    push_delivered_at DATETIME NULL,
    created_at DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP,  
    CONSTRAINT fk_outbox_user FOREIGN KEY (recipient_user_id) REFERENCES users(id) ON DELETE RESTRICT,  
    CONSTRAINT fk_outbox_application FOREIGN KEY (application_id) REFERENCES applications(id) ON DELETE SET NULL,  
    CONSTRAINT fk_outbox_notification FOREIGN KEY (notification_id) REFERENCES notification(id) ON DELETE SET NULL,
    INDEX idx_outbox_dispatch (delivery_status,next_attempt_at),  
    INDEX idx_outbox_lease (delivery_status,claimed_until),
    CONSTRAINT chk_outbox_attempt CHECK (attempt_count >= 0)  
) ENGINE=InnoDB;

CREATE TABLE user_device_tokens (
    id BIGINT AUTO_INCREMENT PRIMARY KEY,
    user_id VARCHAR(50) NOT NULL,
    device_token VARCHAR(512) NOT NULL,
    platform VARCHAR(20) NOT NULL DEFAULT 'android',
    device_id VARCHAR(128) NULL,
    is_active BOOLEAN NOT NULL DEFAULT TRUE,
    last_seen_at DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP,
    created_at DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP,
    UNIQUE KEY uq_user_device_tokens_token (device_token),
    INDEX idx_user_device_tokens_user_active (user_id, is_active),
    CONSTRAINT fk_user_device_tokens_user FOREIGN KEY (user_id) REFERENCES users(id) ON DELETE CASCADE
) ENGINE=InnoDB;

CREATE TABLE high_match_alert_deliveries (
    id BIGINT AUTO_INCREMENT PRIMARY KEY,
    jobseeker_id VARCHAR(50) NOT NULL,
    job_id BIGINT NOT NULL,
    match_score DECIMAL(5,2) NOT NULL,
    notification_id BIGINT NULL,
    alerted_at DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP,
    UNIQUE KEY uq_high_match_alert_seeker_job (jobseeker_id, job_id),
    CONSTRAINT fk_high_match_alert_js FOREIGN KEY (jobseeker_id) REFERENCES jobseeker(id) ON DELETE CASCADE,
    CONSTRAINT fk_high_match_alert_job FOREIGN KEY (job_id) REFERENCES jobs(id) ON DELETE CASCADE,
    CONSTRAINT fk_high_match_alert_notif FOREIGN KEY (notification_id) REFERENCES notification(id) ON DELETE SET NULL
) ENGINE=InnoDB;

CREATE TABLE moderation_rules (  
    id BIGINT AUTO_INCREMENT PRIMARY KEY,  
    rule_name VARCHAR(150) NOT NULL,  
    rule_scope ENUM('JOB','POST','COMMENT','REVIEW','ALL') NOT NULL DEFAULT 'ALL',  
    pattern VARCHAR(500) NULL COMMENT 'Optional deterministic text/pattern check, not an AI model',  
    confidence_threshold DECIMAL(5,2) NOT NULL DEFAULT 80.00 COMMENT '0..100; chosen business default, confirm before production',  
    moderation_action ENUM('FLAG','HIDE','PENDING_REVIEW') NOT NULL DEFAULT 'PENDING_REVIEW',  
    is_active BOOLEAN NOT NULL DEFAULT TRUE,  
    created_at DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP,  
    updated_at DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP ON UPDATE CURRENT_TIMESTAMP,  
    CONSTRAINT chk_rule_confidence CHECK (confidence_threshold BETWEEN 0 AND 100),  
    INDEX idx_rule_active_scope (is_active, rule_scope)  
) ENGINE=InnoDB;

CREATE TABLE moderation_actions (  
    id BIGINT AUTO_INCREMENT PRIMARY KEY,  
    moderator_id VARCHAR(50) NOT NULL,  
    report_id BIGINT NULL,
    content_type ENUM('JOB','POST','COMMENT','REVIEW','USER') NOT NULL,  
    target_id VARCHAR(50) NOT NULL COMMENT 'Polymorphic target identifier',  
    action ENUM('APPROVE','REJECT','HIDE','SHOW','BLOCK','UNBLOCK','CHANGE_ACCOUNT_STATUS') NOT NULL,  
    reason TEXT NULL,  
    previous_status VARCHAR(50) NULL,  
    new_status VARCHAR(50) NULL,  
    created_at DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP,  
    CONSTRAINT fk_mod_action_user FOREIGN KEY (moderator_id) REFERENCES users(id) ON DELETE RESTRICT,  
    INDEX idx_moderation_target (content_type, target_id),  
    INDEX idx_moderation_actor_time (moderator_id, created_at)  
) ENGINE=InnoDB;

CREATE TABLE system_logs (
    id BIGINT AUTO_INCREMENT PRIMARY KEY,
    actor_user_id VARCHAR(50) NULL,
    actor_display_name VARCHAR(255) NULL,
    event_type VARCHAR(100) NOT NULL,
    category ENUM('AUTHENTICATION','DATA_CHANGE','SYSTEM','SECURITY') NOT NULL DEFAULT 'SYSTEM',
    level ENUM('INFORMATION','WARNING','ERROR','CRITICAL') NOT NULL DEFAULT 'INFORMATION',
    message VARCHAR(1000) NOT NULL DEFAULT '',
    source VARCHAR(150) NULL,
    trace_id VARCHAR(100) NULL,
    request_method VARCHAR(10) NULL,
    request_path VARCHAR(2048) NULL,
    status_code INT NULL,
    duration_milliseconds BIGINT NULL,
    details_json JSON NULL,
    created_at DATETIME(3) NOT NULL DEFAULT CURRENT_TIMESTAMP(3),
    INDEX idx_system_log_created_id (created_at, id),
    INDEX idx_system_log_level_created (level, created_at),
    INDEX idx_system_log_category_created (category, created_at),
    INDEX idx_system_log_event_created (event_type, created_at),
    INDEX idx_system_log_actor_created (actor_user_id, created_at),
    INDEX idx_system_log_trace (trace_id),
    CONSTRAINT chk_system_log_status_code CHECK (status_code IS NULL OR status_code BETWEEN 100 AND 599),
    CONSTRAINT chk_system_log_duration CHECK (duration_milliseconds IS NULL OR duration_milliseconds >= 0)
) ENGINE=InnoDB;

CREATE TABLE backup_records (
    id BIGINT AUTO_INCREMENT PRIMARY KEY,
    backup_name VARCHAR(255) NOT NULL,
    status ENUM('CREATING','COMPLETED','FAILED','DELETED','QUEUED') NOT NULL DEFAULT 'CREATING',
    created_at DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP,
    requested_by_user_id VARCHAR(50) NULL,
    reason VARCHAR(500) NULL,
    started_at DATETIME(6) NULL,
    completed_at DATETIME(6) NULL,
    storage_key VARCHAR(255) NULL,
    size_bytes BIGINT NULL,
    sha256 VARCHAR(64) NULL,
    error_message VARCHAR(500) NULL,
    execution_token VARCHAR(32) NULL,
    lease_until DATETIME(6) NULL,
    attempt_count INT NOT NULL DEFAULT 0,
    UNIQUE KEY ux_backup_name (backup_name),
    INDEX idx_backup_status_id (status, id)
) ENGINE=InnoDB;

CREATE TABLE restore_history (
    id BIGINT AUTO_INCREMENT PRIMARY KEY,
    backup_id BIGINT NOT NULL,
    status ENUM('RUNNING','COMPLETED','FAILED','QUEUED') NOT NULL DEFAULT 'QUEUED',
    requested_by_user_id VARCHAR(50) NULL,
    reason VARCHAR(500) NULL,
    requested_at DATETIME(6) NOT NULL,
    started_at DATETIME(6) NULL,
    completed_at DATETIME(6) NULL,
    target_database VARCHAR(64) NULL,
    error_message VARCHAR(500) NULL,
    INDEX idx_restore_status_id (status, id),
    CONSTRAINT fk_restore_backup FOREIGN KEY (backup_id) REFERENCES backup_records(id) ON DELETE RESTRICT
) ENGINE=InnoDB;

CREATE TABLE admin_provinces (
    code VARCHAR(4) PRIMARY KEY,
    name VARCHAR(120) NOT NULL,
    is_major BOOLEAN NOT NULL DEFAULT FALSE
) ENGINE=InnoDB;

CREATE TABLE admin_wards (
    code VARCHAR(8) PRIMARY KEY,
    province_code VARCHAR(4) NOT NULL,
    name VARCHAR(150) NOT NULL,
    boundary_geojson JSON NULL,
    label_point POINT SRID 4326 NULL,
    INDEX idx_admin_wards_prov_name (province_code, name),
    CONSTRAINT fk_admin_wards_province FOREIGN KEY (province_code) REFERENCES admin_provinces(code) ON DELETE CASCADE
) ENGINE=InnoDB;

CREATE TABLE legacy_districts (
    code VARCHAR(8) PRIMARY KEY,
    province_code VARCHAR(4) NOT NULL,
    name VARCHAR(150) NOT NULL,
    boundary_geojson JSON NULL,
    label_point POINT SRID 4326 NULL,
    INDEX idx_legacy_districts_prov_name (province_code, name),
    CONSTRAINT fk_legacy_districts_province FOREIGN KEY (province_code) REFERENCES admin_provinces(code) ON DELETE CASCADE
) ENGINE=InnoDB;

CREATE TABLE ward_legacy_districts (
    ward_code VARCHAR(8) NOT NULL,
    legacy_district_code VARCHAR(8) NOT NULL,
    is_primary BOOLEAN NOT NULL DEFAULT FALSE,
    PRIMARY KEY (ward_code, legacy_district_code),
    INDEX idx_wld_legacy_district (legacy_district_code),
    CONSTRAINT fk_wld_ward FOREIGN KEY (ward_code) REFERENCES admin_wards(code) ON DELETE CASCADE,
    CONSTRAINT fk_wld_legacy_district FOREIGN KEY (legacy_district_code) REFERENCES legacy_districts(code) ON DELETE CASCADE
) ENGINE=InnoDB;

CREATE TABLE campuses (
    id INT AUTO_INCREMENT PRIMARY KEY,
    code VARCHAR(40) NOT NULL,
    university_name VARCHAR(200) NOT NULL,
    campus_name VARCHAR(200) NOT NULL,
    short_label VARCHAR(120) NOT NULL,
    address VARCHAR(255) NOT NULL,
    province_code VARCHAR(4) NOT NULL,
    ward_code VARCHAR(8) NULL,
    legacy_district_code VARCHAR(8) NULL,
    location POINT SRID 4326 NOT NULL,
    is_active BOOLEAN NOT NULL DEFAULT TRUE,
    UNIQUE KEY uq_campuses_code (code),
    SPATIAL INDEX idx_campuses_location (location),
    INDEX idx_campuses_prov_active (province_code, is_active),
    CONSTRAINT fk_campuses_province FOREIGN KEY (province_code) REFERENCES admin_provinces(code) ON DELETE RESTRICT
) ENGINE=InnoDB;

-- ============================================================================  
-- CONFIRMED JOB OFFER & SHIFT COMMITMENT POLICY (2026-10-11)  
-- ============================================================================  
-- 1. Application PENDING can overlap with other PENDING or OFFERED shifts.  
-- 2. Recruiter may transition PENDING -> OFFERED only with an available shift  
--    reservation; shift occupancy = CONFIRMED \+ currently valid OFFERED.  
--    CONFIRMED here means accepted work commitment, not mere recruiter approval.  
-- 3. Default offer expiration is 12 HOURS from offered_at, capped at shift start:  
--    offer_expires_at = MIN(offered_at_utc \+ 12 hours, shift_start_utc).  
--    .NET computes shift_start_utc from work_date/start_time in the job's  
--    local zone (CJS release: Asia/Ho_Chi_Minh) before storing UTC DATETIME.  
--    All OFFER timestamps use UTC DATETIME consistently.  
--    Do not send a new offer after shift start, nor after its calculated deadline.  
-- 4. On CONFIRM: .NET MUST transact using consistent ordering: lock users/jobseeker  
--    row FIRST, then selected shift, then lock other impacted shift records in  
--    ascending shift ID where required. Verify OFFERED and not expired; verify  
--    that no other CONFIRMED shift overlaps this shift using full date/time bounds.  
--    Update chosen Application to CONFIRMED with confirmed_at/responded_at.  
--    For all OTHER overlapping applications of the same jobseeker:  
--      PENDING -> WITHDRAWN, status_reason='AUTO_WITHDRAWN_CONFLICT'  
--      OFFERED -> CANCELLED_CONFLICT, status_reason='AUTO_CANCELLED_CONFLICT'  
--    Each status change is appended to application_status_history. Release  
--    OFFERED reservations automatically by excluding CANCELLED_CONFLICT from count.  
--    Insert in-app notifications and notification_outbox in the SAME transaction.  
--    Recruiters owning impacted shifts receive candidate-unavailable notice;  
--    Job Seeker receives summary of automatically withdrawn/cancelled applications.  
-- 5. On DECLINE: OFFERED -> DECLINED, release temporary reservation and notify  
--    Recruiter. On expiry: OFFERED -> OFFER_EXPIRED (background worker), release  
--    reservation and notify Recruiter \+ Job Seeker. If shift has already started,  
--    expiration MUST run before making new offers; stale OFFERED offers cannot confirm.  
-- 6. Do not classify DECLINED / OFFER_EXPIRED / CANCELLED_CONFLICT / WITHDRAWN  
--    as NO_SHOW. Only CONFIRMED may later become COMPLETED or NO_SHOW.  
-- 7. Conflict check uses exact date/time half-open intervals [start,end), not the  
--    60-minute busy-grid display. A shift with end == another start does not overlap.  
-- 8. Existing unique(jobseeker_id, job_time_slot_id) disallows reapplying to the  
--    SAME shift even if DECLINED/WITHDRAWN; reapplication requires a new decision.  
-- 9. Confirm/decline by Job Seeker is a NEW UC-90; original UC-46 now means  
--    'Send Job Offer', not final Recruiter acceptance. Interview Scheduling is  
--    explicitly FUTURE SCOPE and does not reserve work shift capacity.  
-- 10. Policy in .NET service & worker; MySQL CHECK/ENUM alone cannot enforce  
--     cross-row shift overlap, quota, notification delivery, expiry or RBAC.  
-- 11. Identity authorization: MANAGER changes status only for JOBSEEKER/RECRUITER;  
--     ADMIN changes status for JOBSEEKER/RECRUITER/MANAGER, never ADMIN.  
-- 12. Moderation AI policy: model returns detection \+ confidence; enabled  
--     moderation_rules select configured threshold/action; Manager reviews content  
--     placed in manual queue. Rule precedence still requires product decision.  
-- 13. Brand new DB schema; does NOT migrate existing ACCEPTED applications.  
--     Map existing ACCEPTED to OFFERED or CONFIRMED based on historical commitment  
--     evidence with manual review before applying these state transitions.  
-- ============================================================================

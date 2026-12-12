-- Satu bukti foto Gramedika untuk setiap sesi Layanan Program KFR (kunci: no_rawat sesi, sama dengan layanan_program_kfr).
CREATE TABLE IF NOT EXISTS gramedika_bukti_foto_program_kfr (
    no_rawat VARCHAR(17) CHARACTER SET latin1 COLLATE latin1_swedish_ci NOT NULL,
    foto MEDIUMBLOB NOT NULL,
    PRIMARY KEY (no_rawat),
    CONSTRAINT gramedika_bukti_foto_program_kfr_sesi_fk FOREIGN KEY (no_rawat)
        REFERENCES layanan_program_kfr (no_rawat)
        ON DELETE CASCADE ON UPDATE CASCADE
) ENGINE=InnoDB;

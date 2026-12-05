-- Satu bukti foto Gramedika untuk setiap layanan KFR.
CREATE TABLE IF NOT EXISTS gramedika_bukti_foto_kfr (
    no_rawat VARCHAR(17) CHARACTER SET latin1 COLLATE latin1_swedish_ci NOT NULL,
    foto MEDIUMBLOB NOT NULL,
    PRIMARY KEY (no_rawat),
    CONSTRAINT gramedika_bukti_foto_kfr_layanan_fk FOREIGN KEY (no_rawat)
        REFERENCES layanan_kedokteran_fisik_rehabilitasi (no_rawat)
        ON DELETE CASCADE ON UPDATE CASCADE
) ENGINE=InnoDB;

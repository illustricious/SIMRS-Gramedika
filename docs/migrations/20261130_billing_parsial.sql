-- Correlation record for payments created by Gramedika's partial outpatient billing.
-- Khanza tables do not retain the complete source key for each partial payment,
-- so exact cancellation requires this additive, application-owned table.
CREATE TABLE IF NOT EXISTS `grm_billing_parsial` (
  `id` bigint unsigned NOT NULL AUTO_INCREMENT,
  `no_rawat` varchar(17) NOT NULL,
  `no_nota` varchar(17) NOT NULL,
  `source_key` varchar(250) NOT NULL,
  `source_kind` varchar(24) NOT NULL,
  `billing_status` varchar(24) NOT NULL,
  `billing_noindex` int(11) NOT NULL,
  `tanggal_byr` date NOT NULL,
  `nama_bayar` varchar(50) NOT NULL,
  `jumlah` decimal(20,4) NOT NULL,
  `nama_layanan` varchar(200) NOT NULL,
  `jurnal_json` longtext NOT NULL,
  `status` enum('Aktif','Dibatalkan') NOT NULL DEFAULT 'Aktif',
  `waktu_buat` datetime NOT NULL,
  `petugas_buat` varchar(20) NOT NULL,
  `waktu_batal` datetime DEFAULT NULL,
  `petugas_batal` varchar(20) DEFAULT NULL,
  PRIMARY KEY (`id`),
  KEY `idx_grm_billing_parsial_rawat` (`no_rawat`,`status`),
  KEY `idx_grm_billing_parsial_sumber` (`no_rawat`,`source_key`,`status`),
  KEY `idx_grm_billing_parsial_nota` (`no_nota`)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_unicode_ci;

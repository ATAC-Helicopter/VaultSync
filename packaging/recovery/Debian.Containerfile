# Pinned amd64 Debian root input for the offline media assembler.
FROM docker.io/library/debian@sha256:110eb7328fd5fe79e6ffe98b9049db1d444f645f6978f5b3575aefdf998d4dea

RUN set -eu; \
    test "$(dpkg --print-architecture)" = amd64; \
    printf '%s\n' \
      'deb [check-valid-until=no signed-by=/usr/share/keyrings/debian-archive-keyring.gpg] https://snapshot.debian.org/archive/debian/20261228T000000Z/ trixie main' \
      'deb [check-valid-until=no signed-by=/usr/share/keyrings/debian-archive-keyring.gpg] https://snapshot.debian.org/archive/debian-security/20270101T120000Z/ trixie-security main' \
      > /etc/apt/sources.list.d/recovery.list; \
    printf '%s\n' 'Dir::Etc::sourcelist "/etc/apt/sources.list.d/recovery.list";' \
      'Dir::Etc::sourceparts "-";' 'Acquire::https::CaInfo "/run/build-ca.pem";' \
      'Acquire::Retries "2";' 'Acquire::https::Timeout "30";' \
      > /etc/apt/apt.conf.d/99-recovery-build; \
    apt-get -o APT::Update::Error-Mode=any update; \
    cd /var/lib/apt/lists; \
    printf '%s\n' \
      'bfacad4ca61899ce20d4a0d439f29339f66541561b67506364efb88e27dee870  snapshot.debian.org_archive_debian_20261228T000000Z_dists_trixie_InRelease' \
      '5193b00230e89d1921c70756f6603678cc381c598be21af36505e1830d52c869  snapshot.debian.org_archive_debian-security_20270101T120000Z_dists_trixie-security_InRelease' \
      | sha256sum -c -; \
    DEBIAN_FRONTEND=noninteractive apt-get -y --with-new-pkgs --no-install-recommends upgrade; \
    DEBIAN_FRONTEND=noninteractive apt-get install -y --no-install-recommends \
      systemd-sysv dbus libbpf1 udev linux-image-amd64 initramfs-tools grub-efi-amd64-bin \
      xserver-xorg-core xserver-xorg-input-libinput kbd libfontconfig1 \
      libicu76 libssl3t64 libx11-6 libxrandr2 libxcursor1 libxi6 libglib2.0-0t64; \
    dpkg-query -W -f='${binary:Package}\t${Version}\n' | LC_ALL=C sort > /usr/share/vaultsync-recovery-packages.tsv; \
    install -d /var/tmp; \
    apt-get clean

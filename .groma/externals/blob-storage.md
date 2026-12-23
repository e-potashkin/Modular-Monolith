---
type: C4 System
title: Blob storage
description: Probed for readiness only.
status: stable
groma:
  id: blob-storage
  technology: Azure Blob Storage
  color: red
  icon: storage
---

An object store that a service built from the skeleton can use. No code here reads or writes data in it: the health checks probe it when its connection string is configured.

---
type: C4 System
title: Redis
description: Probed for readiness only.
status: stable
groma:
  id: redis
  technology: Redis
  color: red
  icon: cache
---

A cache that a service built from the skeleton can use. No code here reads or writes data in it: the health checks probe it when its connection string is configured.

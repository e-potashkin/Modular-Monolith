---
type: C4 System
title: MongoDB
description: Probed for readiness only.
status: stable
groma:
  id: mongodb
  technology: MongoDB
  color: red
  icon: document
---

A document store that a service built from the skeleton can use. No code here reads or writes data in it: the health checks probe it when its connection string is configured.

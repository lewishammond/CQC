---
id: T-0029
title: Guard against empty ScoreOperation in Utility graphs
status: backlog
assignee: me
author: claude
created: 2026-12-02 22:10
updated: 2026-12-02 22:10
---

## Description

Stale ShipCore.utilityai import made bots hold fire. Check UtilityGraphIntegrityTests catches an empty ScoreOperation; extend if not.

## Acceptance

- EditMode test fails on an empty ScoreOperation

## Claude log

## Feedback

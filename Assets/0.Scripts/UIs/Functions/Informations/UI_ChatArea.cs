using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;



public class UI_ChatArea : UIBase
{
	GameObject mainChatClaimer;
	ChatContainer mainChatContainer;
	List<ChatData> mainChatSequence;
	ChatData? mainChatCurrent = null;
	ITextBubble mainChatBubble = null;
	int mainChatIndex = -1;

	[SerializeField] Image chatScreen;
	[SerializeField] UI_TextBubble narrationBubble;
	[SerializeField] UI_TextBubble introduceBubble;

	float nextValidTime;

	readonly Dictionary<GameObject, UI_ChatBubble> bubbleDictionary = new();

	void Clear()
	{
		mainChatClaimer = null;
		mainChatContainer = null;
		mainChatSequence = null;
		mainChatCurrent = null;
		mainChatBubble = null;
		mainChatIndex = -1;
	}

	public override void Registration(UIManager manager)
	{
		base.Registration(manager);
		ChatEvents.OnClaimTemporaryChat -= CreateTemporaryChat;
		ChatEvents.OnClaimTemporaryChat += CreateTemporaryChat;
		ChatEvents.OnClaimMainChatContainer -= SetMainChatContainer;
		ChatEvents.OnClaimMainChatContainer += SetMainChatContainer;
		ChatEvents.OnClaimMainChatSequence -= SetMainChatSequence;
		ChatEvents.OnClaimMainChatSequence += SetMainChatSequence;
		ChatEvents.OnClaimMainChatEnd -= EndMainChatSequence;
		ChatEvents.OnClaimMainChatEnd += EndMainChatSequence;
    }

    public override void Unregistration(UIManager manager)
	{
		base.Unregistration(manager);
		OnMainChatEnd();
		ChatEvents.OnClaimTemporaryChat -= CreateTemporaryChat;
		ChatEvents.OnClaimMainChatContainer -= SetMainChatContainer;
		ChatEvents.OnClaimMainChatSequence -= SetMainChatSequence;
		ChatEvents.OnClaimMainChatEnd -= EndMainChatSequence;
		bubbleDictionary.Clear();
    }

    public void OnMainChatStart()
	{
		InputManager.ClaimSelectByCharacter(null);
        InputManager.OnMouseLeftButton -= OnClick;
        InputManager.OnMouseLeftButton += OnClick;
        InputManager.OnMouseRightButton -= OnClick;
        InputManager.OnMouseRightButton += OnClick;
        InputManager.OnConfirm -= OnConfirm;
		InputManager.OnConfirm += OnConfirm;
		InputManager.OnGoFirstTurn -= OnFirst;
		InputManager.OnGoFirstTurn += OnFirst;
		InputManager.OnGoNextTurn -= OnNext;
		InputManager.OnGoNextTurn += OnNext;
		InputManager.OnGoPrevTurn -= OnPrev;
		InputManager.OnGoPrevTurn += OnPrev;
		InputManager.OnGoFinalTurn -= OnSkip;
		InputManager.OnGoFinalTurn += OnSkip;
		ChatEvents.isMainChatMode = true;
        if (chatScreen) chatScreen.raycastTarget = ChatEvents.isMainChatMode;
    }

	public void OnMainChatEnd()
	{
		if (!ChatEvents.isMainChatMode) return;
		ChatEvents.isMainChatMode = false;
        InputManager.OnMouseLeftButton -= OnClick;
        InputManager.OnMouseRightButton -= OnClick;
        InputManager.OnConfirm -= OnConfirm;
		InputManager.OnGoFirstTurn -= OnFirst;
		InputManager.OnGoNextTurn -= OnNext;
		InputManager.OnGoPrevTurn -= OnPrev;
		InputManager.OnGoFinalTurn -= OnSkip;
		if (chatScreen) chatScreen.raycastTarget = ChatEvents.isMainChatMode;
    }

    UI_ChatBubble GetBubble(GameObject from)
	{
		if (!from) return null;
		if (bubbleDictionary.TryGetValue(from, out UI_ChatBubble targetBubble)) return targetBubble;
		return null;
	}

	ITextBubble GetOrCreateBubble(GameObject from, ChatStyle style) => style switch
	{
		ChatStyle.ChatBubble => GetOrCreateBubble(from),
		ChatStyle.Narration => narrationBubble,
		ChatStyle.Introduce => introduceBubble,
		_ => null,
	};

	UI_ChatBubble GetOrCreateBubble(GameObject from)
	{
		if (!from) return null;
		UI_ChatBubble targetBubble = GetBubble(from);
		if (bubbleDictionary.TryGetValue(from, out targetBubble)) return targetBubble;
		UIBase instance = UIManager.ClaimCreateUI("ChatBubble", transform);
		SetChild(instance);
		if (instance.TryGetComponent(out targetBubble))
		{
			targetBubble.SetObject(from);
			targetBubble.OnBubbleDestroy -= OnBubbleDestroy;
			targetBubble.OnBubbleDestroy += OnBubbleDestroy;
			bubbleDictionary.Add(from, targetBubble);
		}
		return targetBubble;
	}


    void OnClick(bool value, Vector2 screenPosition, Vector3 worldPosition)
    {
        if (InputManager.CursorHoverObject != gameObject) return;
        OnConfirm(value);
    }

    void OnConfirm(bool value)
    {
        if (!value || GameManager.IsPaused) return;
		if (Time.time < nextValidTime) return;
		NextMainChatSequence();
    }

	public void Confirm() => OnConfirm(true);

	public void OnFirst(bool value) => SetMainChatIndex(0);
	public void OnNext(bool value) => NextMainChatSequence();
	public void OnPrev(bool value) => PrevMainChatSequence();
	public void OnSkip(bool value) => Skip();
	public void Skip() => EndMainChatSequence(true);

	void OnBubbleDestroy(GameObject oldObject)
	{
		bubbleDictionary.Remove(oldObject);
	}

	void CreateTemporaryChat(GameObject from, string nameTag, string context, float closeTime)
	{
		UI_ChatBubble targetBubble = GetOrCreateBubble(from);
		if (!targetBubble) return;
		targetBubble.SetText(nameTag, context);
		targetBubble.SetTimer(closeTime);
	}
	public static void ClaimMainSequenceFromName(GameObject claimer, in string sequenceName)
	{
		ChatContainer container = DataManager.LoadDataFile<ChatContainer>(sequenceName);
		ChatEvents.OnClaimMainChatContainer(claimer, container);
	}

	public void SetMainChatContainer(GameObject claimer, ChatContainer container)
	{
		mainChatContainer = container;
		SetMainChatSequence(claimer, container.sequence);
	}
	public void SetMainChatSequence(GameObject claimer, IEnumerable<ChatData> sequence)
	{
		mainChatClaimer = claimer;
		mainChatSequence = sequence.ToList();
		NextMainChatSequence();
	}

	public void SetMainChatSequence(GameObject claimer, in ChatSequence sequence) => SetMainChatSequence(claimer, (IEnumerable<ChatData>)sequence);

	public void PrevMainChatSequence()
	{
		if (mainChatIndex <= 0) return;
		SetMainChatIndex(mainChatIndex - 1);
	}

	public void NextMainChatSequence() => SetMainChatIndex(mainChatIndex + 1);

	public void SetMainChatIndex(int newIndex)
	{
		if (mainChatSequence is null) return;
		mainChatIndex = newIndex;
		if (!mainChatSequence.TryGetValue(mainChatIndex, out ChatData mainChatLoaded))
		{
			EndMainChatSequence(false);
			return;
		}

		nextValidTime = Time.time + Mathf.Max(0.5f, mainChatLoaded.delayForNext);
		mainChatLoaded.from = mainChatLoaded.FromFinder(mainChatClaimer);
		if (mainChatLoaded.isCameraLock)
		{
			GameObject findTarget = mainChatLoaded.cameraLock.LockTargetFinder(mainChatClaimer);
			if (!findTarget) findTarget = mainChatLoaded.from;
			if (findTarget) mainChatLoaded.cameraLock.lockTarget = findTarget.transform;
		}

		mainChatCurrent = mainChatLoaded;
		if (mainChatLoaded.isCameraLock) CameraManager.ClaimCameraLock(mainChatLoaded.cameraLock);
		else CameraManager.ClaimCameraUnlock(false);
		CreateMainChat(mainChatLoaded);
    }

	public void EndMainChatSequence(bool immediately)
	{
		if (mainChatCurrent is null) return;
		EndChat(mainChatCurrent);
		OnMainChatEnd();
		CameraManager.ClaimCameraUnlock(immediately);
		if(mainChatContainer && mainChatContainer.isCameraReturnToOrigin) CameraManager.ClaimCameraReturn(immediately);
		Clear();
	}


	void CreateMainChat(in ChatData data)
	{
		ITextBubble newMainChat = GetOrCreateBubble(data.from, data.style);
		newMainChat ??= narrationBubble;
		if(mainChatBubble is not null && newMainChat != mainChatBubble) mainChatBubble.Close();
		mainChatBubble = newMainChat;
		if (mainChatBubble is null) return;
		mainChatBubble.SetText(data);
		mainChatBubble.SetNextGuide();
		OnMainChatStart();
		ChatEvents.ClaimMainChatData(mainChatClaimer, data);
    }

	void EndChat(in ChatData? data)
	{
		if(data is null) return;
		if (mainChatBubble is null) return;
		mainChatBubble.Close();
	}
}
